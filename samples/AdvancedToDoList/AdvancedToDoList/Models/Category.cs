using System.Threading.Tasks;

namespace AdvancedToDoList.Models;

/// <summary>
/// Represents a category for organizing ToDoItems.
/// Uses record type for value-based equality and immutable design principles.
/// Categories provide color coding and organizational structure to ToDoItems.
/// </summary>
public partial record Category
{
    /// <summary>
    /// Gets or sets the unique identifier for the category.
    /// Null for new categories that haven't been saved to the database yet.
    /// </summary>
    public long? Id { get; set; }
    
    /// <summary>
    /// Gets or sets the display name of the category.
    /// This property is required and must be provided for valid categories.
    /// </summary>
    /// <remarks>This property is required</remarks>
    public string? Name { get; set; }

    /// <summary>
    /// Gets or sets the optional description of the category.
    /// Provides additional context about the category's purpose or scope.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Gets or sets the color of the category in "#AARRGGBB" hexadecimal format.
    /// Used for visual distinction in the UI to help users quickly identify categories.
    /// The format includes alpha (transparency) and RGB components.
    /// </summary>
    /// <example>#FFFF0000 => (A=255, R=255, G=0, B=0) => Red</example>
    public string? Color { get; set; }
}
