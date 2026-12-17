namespace TuitionCenter.DAL.Models;

// Response models (XxxResponse) are plain records filled from stored-procedure result sets by the DAL
// classes. They carry only the columns a screen needs. Property names become the JSON field names
// (camelCase), so renaming a property changes the API response; renaming the type does not.

/// <summary>Any lookup row with an id and a name (subjects, for example).</summary>
public sealed record IdNameResponse(int Id, string Name);

/// <summary>One page of rows plus the total number of rows that match the filter.</summary>
public sealed record PagedResponse<T>(int Total, List<T> Items);
