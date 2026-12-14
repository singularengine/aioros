using System.Threading.Tasks;
using AdvancedToDoList.Helper;
using Dapper;

namespace AdvancedToDoList.Models;

public partial record Category
{
    /// <summary>
    /// Asynchronously saves this category to the database.
    /// Uses SQLite's REPLACE INTO statement to handle both insert and update operations.
    /// Updates the Id property with the database-assigned identifier for new records.
    /// </summary>
    /// <returns>true if save was successful, otherwise false</returns>
    public async Task<bool> SaveAsync(DatabaseHelper database)
    {
        try
        {
            await using var connection = await database.GetOpenConnectionAsync();
            
            // SQLite REPLACE INTO statement handles both insert and update operations:
            // - If Id is null: creates new record and returns the new ID
            // - If Id exists: updates existing record and returns the same ID
            // Last_insert_rowid() returns the ID of the saved record
            Id = await connection.ExecuteScalarAsync<long?>(
                """
                REPLACE INTO Category (Id, Name, Description, Color)
                        VALUES (@Id, @Name, @Description, @Color);
                SELECT Last_insert_rowid();
                """, this
            );
            
            // Sync with Indexed-DB for browser platform compatibility
            await database.SyncUnderlyingDatabaseAsync();
            
            return Id != null;
        }
        catch
        {
            // In production, consider logging the exception for debugging
            return false;
        }
    }

    /// <summary>
    /// Asynchronously deletes this category from the database.
    /// Only works if the category has been previously saved (has a valid Id).
    /// Note: Deleting a category that's in use by ToDoItems may cause orphaned references.
    /// </summary>
    /// <returns>true if deletion was successful, otherwise false</returns>
    public async Task<bool> DeleteAsync(DatabaseHelper database)
    {
        try
        {
            // Cannot delete if the category hasn't been saved to the database yet
            if (Id == null)
            {
                return false;
            }
            
            await using var connection = await database.GetOpenConnectionAsync();
            await connection.ExecuteAsync(
                """
                DELETE FROM Category WHERE Id = @Id;
                """, this
            );
            
            // Sync changes with Indexed-DB for browser platform compatibility
            await database.SyncUnderlyingDatabaseAsync();
            
            return true;
        }
        catch
        {
            // In production, consider logging the exception for debugging purposes
            return false;
        }
    }
}
