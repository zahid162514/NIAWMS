using System.Data.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NIAWMS.Domain.Organization;

namespace NIAWMS.Web.Components.Recovery;

public enum TransactionArea
{
    Requests,
    Custody,
    Stock,
    StockReview,
    Maintenance
}

// Presentation policy only. Application services remain responsible for authorization,
// transaction execution, concurrency and idempotency. No operation is retried here.
public static class TransactionRecovery
{
    public static bool CanHandle(RuleException error) =>
        error.Code is not ("Forbidden" or "NotFound");

    public static bool IsUnconfirmed(RuleException error) =>
        error.Code == "PostingOutcomeUnknown";

    public static bool IsTransportFailure(Exception error) =>
        error is DbException or TimeoutException;

    // Null means the existing global authorization/not-found handling owns the error.
    public static int? StatusFor(TransactionArea area, RuleException error)
    {
        if (!CanHandle(error)) return null;
        if (IsUnconfirmed(error)) return StatusCodes.Status503ServiceUnavailable;
        if (error.Code is "Conflict" or "IdempotencyConflict") return StatusCodes.Status409Conflict;

        var conflict = area switch
        {
            TransactionArea.Requests => error.Code == "InvalidRequestState",
            TransactionArea.Custody => error.Code is "InvalidRequestState" or "AssetAlreadyIssued" or "CustodyAlreadyReturned",
            TransactionArea.Stock => false,
            TransactionArea.StockReview => error.Code is "StaleSnapshot" or "InvalidReviewState",
            TransactionArea.Maintenance => error.Code is "FaultAlreadyClosed" or "InvalidServiceState",
            _ => throw new ArgumentOutOfRangeException(nameof(area))
        };
        return conflict ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest;
    }

    // Call only from a filtered catch. Keep module-specific wording and field mapping.
    public static void ApplyRule(Controller controller, TransactionArea area, RuleException error,
        Func<string, string> message, string field = "")
    {
        var status = StatusFor(area, error);
        if (status is null)
            throw new InvalidOperationException("Authorization and not-found errors must remain with global handling.", error);
        controller.ModelState.AddModelError(field, message(error.Code));
        controller.Response.StatusCode = status.Value;
    }

    public static void MarkUnconfirmed(Controller controller) =>
        controller.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;

    public static void EnsureInvalid(Controller controller)
    {
        if (controller.Response.StatusCode < 400)
            controller.Response.StatusCode = StatusCodes.Status400BadRequest;
    }
}
