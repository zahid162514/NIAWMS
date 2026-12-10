using NIAWMS.Web.Components.Recovery;
using System.Data.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NIAWMS.Domain.Organization;


namespace NIAWMS.Web.Tests;

public sealed class TransactionRecoveryTests
{
    public static IEnumerable<object[]> OriginalStatusCases()
    {
        var additional = new Dictionary<TransactionArea, string[]>
        {
            [TransactionArea.Requests] = ["InvalidRequestState"],
            [TransactionArea.Custody] = ["InvalidRequestState", "AssetAlreadyIssued", "CustodyAlreadyReturned"],
            [TransactionArea.Stock] = [],
            [TransactionArea.StockReview] = ["StaleSnapshot", "InvalidReviewState"],
            [TransactionArea.Maintenance] = ["FaultAlreadyClosed", "InvalidServiceState"]
        };
        var codes = additional.Values.SelectMany(c => c).Concat([
            "Forbidden", "NotFound", "Conflict", "IdempotencyConflict", "PostingOutcomeUnknown",
            "InvalidQuantity", "WholeUnitsRequired", "OtherRule"]).Distinct();
        foreach (var area in additional.Keys)
        foreach (var code in codes)
        {
            int? expected = code is "Forbidden" or "NotFound" ? null
                : code == "PostingOutcomeUnknown" ? 503
                : code is "Conflict" or "IdempotencyConflict" || additional[area].Contains(code) ? 409 : 400;
            yield return new object[] { area, code, expected ?? -1 };
        }
    }

    [Theory]
    [MemberData(nameof(OriginalStatusCases))]
    public void ClassificationMatchesOriginalModulePolicy(TransactionArea area, string code, int expectedStatus)
    {
        int? expected = expectedStatus == -1 ? null : expectedStatus;
        var error = new RuleException(code);
        Assert.Equal(expected, TransactionRecovery.StatusFor(area, error));
        Assert.Equal(expected.HasValue, TransactionRecovery.CanHandle(error));
        Assert.Equal(expected == 503, TransactionRecovery.IsUnconfirmed(error));
    }

    private sealed class StubController : Controller { }
    private sealed class StubDatabaseException : DbException { }
    private static Controller ControllerWithResponse() => new StubController
    {
        ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
    };

    [Fact]
    public void RuleApplicationRetainsCallerSpecificFieldAndMessage()
    {
        using var controller = ControllerWithResponse();
        TransactionRecovery.ApplyRule(controller, TransactionArea.StockReview, new RuleException("InvalidQuantity"),
            code => "Original message: " + code, "CountedQuantity");
        Assert.Equal(400, controller.Response.StatusCode);
        Assert.Equal("Original message: InvalidQuantity", Assert.Single(controller.ModelState["CountedQuantity"]!.Errors).ErrorMessage);
        Assert.False(controller.ModelState.ContainsKey(""));
    }

    [Fact]
    public void AuthorizationAndNotFoundAreNotAppliedAsValidation()
    {
        using var controller = ControllerWithResponse();
        foreach (var code in new[] { "Forbidden", "NotFound" })
            Assert.Throws<InvalidOperationException>(() => TransactionRecovery.ApplyRule(controller, TransactionArea.Stock,
                new RuleException(code), value => value));
        Assert.Equal(200, controller.Response.StatusCode);
        Assert.True(controller.ModelState.IsValid);
    }

    [Fact]
    public void TransportFailureAndFallbackPreserveUnconfirmedStatus()
    {
        using var controller = ControllerWithResponse();
        Assert.True(TransactionRecovery.IsTransportFailure(new TimeoutException()));
        Assert.True(TransactionRecovery.IsTransportFailure(new StubDatabaseException()));
        Assert.False(TransactionRecovery.IsTransportFailure(new OperationCanceledException()));
        Assert.False(TransactionRecovery.IsTransportFailure(new InvalidOperationException()));
        TransactionRecovery.EnsureInvalid(controller);
        Assert.Equal(400, controller.Response.StatusCode);
        TransactionRecovery.ApplyRule(controller, TransactionArea.Stock, new RuleException("Conflict"), code => code);
        TransactionRecovery.EnsureInvalid(controller);
        Assert.Equal(409, controller.Response.StatusCode);
        TransactionRecovery.MarkUnconfirmed(controller);
        TransactionRecovery.EnsureInvalid(controller);
        Assert.Equal(503, controller.Response.StatusCode);
    }
}
