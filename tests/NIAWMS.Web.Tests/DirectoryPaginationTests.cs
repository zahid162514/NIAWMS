using NIAWMS.Application.Common.Pagination;
using NIAWMS.Web.Components.Pagination;
using NIAWMS.Application.Catalog;


namespace NIAWMS.Web.Tests;

public sealed class DirectoryPaginationTests
{
    [Fact] public void RangeUsesActualRowsAndPreservesExplicitFilters()
    {
        var page = new Page<int>([26,27,28],28,2,25);
        var pager = DirectoryPagination.Create(page,"Index","Asset pages",("term","Camera & lens"),("includeArchived",true),("itemId",null));
        Assert.Equal(26,pager.FirstRecord);
        Assert.Equal(28,pager.LastRecord);
        Assert.True(pager.HasPrevious);
        Assert.False(pager.HasNext);
        var route = pager.RouteFor(1);
        Assert.Equal("Camera & lens",route["term"]);
        Assert.Equal("True",route["includeArchived"]);
        Assert.Equal("1",route["page"]);
        Assert.False(route.ContainsKey("itemId"));
    }
    [Fact] public void OutOfRangePageCanReturnDirectlyToValidPage()
    {
        var pager=DirectoryPagination.Create(new Page<int>([],27,9999),"Queue","Request pages",("mine",false));
        Assert.True(pager.OutOfRange);
        Assert.Equal(2,pager.LastPage);
        Assert.Equal(0,pager.FirstRecord);
        Assert.Equal("2",pager.RouteFor(9999)["page"]);
        Assert.Equal("False",pager.RouteFor(2)["mine"]);
    }
    [Fact] public void EmptyResultHasOnePageWithoutInventedRange()
    {
        var pager=DirectoryPagination.Create(new Page<int>([],0,1),"Index","Pages");
        Assert.Equal(1,pager.LastPage);
        Assert.Equal(0,pager.LastRecord);
        Assert.False(pager.HasPrevious);
        Assert.False(pager.HasNext);
        Assert.Equal(new[]{1},pager.NearbyPages.ToArray());
    }
    [Fact] public void ExistingServerPageLimitIsRespected()
    {
        var pager=DirectoryPagination.Create(new Page<int>([1],500_000,10_000),"Table","Report pages",("pageSize",25),("sort","newest"));
        Assert.Equal(10_000,pager.LastPage);
        Assert.False(pager.HasNext);
        Assert.Equal(new[]{9998,9999,10000},pager.NearbyPages.ToArray());
        Assert.Equal("10000",pager.RouteFor(10001)["page"]);
        Assert.Equal("newest",pager.RouteFor(10000)["sort"]);
    }
    [Fact] public void ReservedPageKeyCannotOverrideRequestedPage()
    {
        var pager=DirectoryPagination.Create(new Page<int>([1],100,1,10),"Table","Report pages",("page",99),("kind","Assets"),("view","Available"),("pageSize",10));
        Assert.Equal("2",pager.RouteFor(2)["page"]);
        Assert.Equal("Available",pager.RouteFor(2)["view"]);
        Assert.Equal("10",pager.RouteFor(2)["pageSize"]);
        Assert.Equal(new[]{1,2,3},pager.NearbyPages.ToArray());
    }
}
