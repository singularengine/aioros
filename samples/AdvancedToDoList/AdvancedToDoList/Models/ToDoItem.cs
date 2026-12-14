using System;
using System.Diagnostics;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace AdvancedToDoList.Models;

/// <summary>
/// The ToDoItem-Model
/// </summary>
public partial record ToDoItem
{
    /// <summary>
    /// Gets or sets the ID of the ToDoItem.
    /// </summary>
    public long? Id { get; set; }
    
    /// <summary>
    /// Gets or sets the Category of the ToDoItem.
    /// </summary>
    /// <remarks>
    /// This property is ignored during I/O operations. Use <see cref="CategoryId"/> instead.
    /// </remarks>
    [JsonIgnore]
    public Category? Category { get; set; }

    /// <summary>
    /// Foreign key to the related Category (nullable).
    /// </summary>
    public long? CategoryId { get; set; }
    
    /// <summary>
    /// Gets or sets the Title of the ToDoItem.
    /// </summary>
    /// <remarks>This property is required.</remarks>
    public string? Title { get; set; }
    
    /// <summary>
    /// Gets or sets the Priority of the ToDoItem. The default value is <see cref="Priority.Medium"/>.
    /// </summary>
    /// <remarks>We cast this to int to avoid reflection during I/O operations.</remarks>
    public int Priority { get; set; } = (int)Models.Priority.Medium;
    
    /// <summary>
    /// Gets or sets the Description of the ToDoItem. 
    /// </summary>
    /// <remarks>This property is optional.</remarks>
    public string? Description { get; set; } 
    
    /// <summary>
    /// Gets or sets the DueDate of the ToDoItem. The default value is 7 days from now.
    /// </summary>
    /// <remarks>This property is required</remarks>
    public DateTime DueDate { get; set; } = DateTime.Now.AddDays(7);
    
    /// <summary>
    /// Gets or sets the Progress of the ToDoItem. The default value is 0.
    /// </summary>
    public int Progress { get; set; }
    
    /// <summary>
    /// Gets or sets the CreatedDate of the ToDoItem. The default value is <see cref="DateTime.Now"/>.
    /// </summary>
    public DateTime CreatedDate { get; set; } = DateTime.Now;
    
    /// <summary>
    /// Gets or sets the CompletedDate of the ToDoItem. As long as this property is null, the ToDoItem is not completed.
    /// </summary>
    public DateTime? CompletedDate { get; set; }
}
