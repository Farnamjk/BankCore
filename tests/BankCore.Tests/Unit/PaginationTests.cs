using BankCore.Application.Common;

namespace BankCore.Tests.Unit;

/// <summary>Tests the shared paging rules (page clamping, page-size cap, total pages).</summary>
public class PaginationTests
{
    [Fact]
    public void Page_BelowOne_ClampsToOne()
    {
        var query = new PagedQuery { Page = 0 };
        Assert.Equal(1, query.Page);
    }

    [Fact]
    public void PageSize_Above100_CapsAt100()
    {
        var query = new PagedQuery { PageSize = 500 };
        Assert.Equal(100, query.PageSize);
    }

    [Fact]
    public void PageSize_BelowOne_FallsBackTo20()
    {
        var query = new PagedQuery { PageSize = 0 };
        Assert.Equal(20, query.PageSize);
    }

    [Theory]
    [InlineData(0, 20, 0)]
    [InlineData(1, 20, 1)]
    [InlineData(21, 20, 2)]
    [InlineData(40, 20, 2)]
    [InlineData(41, 20, 3)]
    public void TotalPages_Math(int total, int pageSize, int expected)
    {
        var result = new PagedResult<int>
        {
            Items = Array.Empty<int>(),
            TotalCount = total,
            Page = 1,
            PageSize = pageSize
        };
        Assert.Equal(expected, result.TotalPages);
    }
}
