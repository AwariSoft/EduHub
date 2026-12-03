namespace EduHub.Data;

/// <summary>
/// Names of the Course global query filters. Only explicitly authorised historical queries (orders, receipts,
/// refunds, financial reporting) may bypass <see cref="SoftDelete"/>, and they must name it; never IgnoreQueryFilters() unnamed.
/// </summary>
public static class CourseQueryFilters
{
    public const string SoftDelete = "Course.SoftDelete";
}
