using NIAWMS.Application.Common.Pagination;
using System.Globalization;
using NIAWMS.Application.Catalog;

namespace NIAWMS.Web.Components.Pagination;

public sealed record DirectoryPagination(string Action, string Label, int Number, int Pages, int Total, int PageSize, int RowCount, IReadOnlyDictionary<string,string> Filters)
{
    public int LastPage => Math.Clamp(Pages, 1, 10000);
    public bool OutOfRange => Number > LastPage;
    public int FirstRecord => RowCount == 0 ? 0 : (Number - 1) * PageSize + 1;
    public int LastRecord => RowCount == 0 ? 0 : FirstRecord + RowCount - 1;
    public bool HasPrevious => Number > 1;
    public bool HasNext => Number < LastPage;
    public IEnumerable<int> NearbyPages => Enumerable.Range(Math.Max(1, Math.Min(Number, LastPage) - 2),
        Math.Min(LastPage, Math.Min(Number, LastPage) + 2) - Math.Max(1, Math.Min(Number, LastPage) - 2) + 1);
    public Dictionary<string,string> RouteFor(int page)
    {
        var route = new Dictionary<string,string>(Filters, StringComparer.OrdinalIgnoreCase);
        route["page"] = Math.Clamp(page, 1, LastPage).ToString(CultureInfo.InvariantCulture);
        return route;
    }
    public static DirectoryPagination Create<T>(Page<T> data, string action, string label, params (string Key, object? Value)[] filters)
    {
        var route = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in filters)
        {
            if (value is not null && !string.Equals(key, "page", StringComparison.OrdinalIgnoreCase))
            {
                var text = Convert.ToString(value, CultureInfo.InvariantCulture);
                if (!string.IsNullOrEmpty(text)) route[key] = text;
            }
        }
        return new(action, label, data.Number, data.Pages, data.Total, data.PageSize, data.Rows.Count, route);
    }
}
