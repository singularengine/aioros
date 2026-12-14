using System;
using System.Diagnostics;
using System.Threading.Tasks;
using AdvancedToDoList.Helper;
using Dapper;

namespace AdvancedToDoList.Models;

public partial record ToDoItem
{
    /// <summary>
    /// This method tries to save this item into the DB.
    /// </summary>
    /// <returns>true if save was successful, otherwise false</returns>
    public async Task<bool> SaveAsync(DatabaseHelper database)
    {
        try
        {
            await using var connection = await database.GetOpenConnectionAsync();
            
            // We are using SQLite. This allows us to use the "REPLACE INTO" statement, which will 
            // update an existing record if found, otherwise it will create a new record.
            // The function "Last_insert_rowid()" will return the ID of the record we saved. 
            Id = await connection.ExecuteScalarAsync<long?>(
                """
                REPLACE INTO ToDoItem (Id, CategoryId, Title, Priority, Description, DueDate, Progress, CreatedDate, CompletedDate)
                        VALUES (@Id, @CategoryId, @Title, @Priority, @Description, @DueDate, @Progress, @CreatedDate, @CompletedDate);
                SELECT Last_insert_rowid();
                """, this //{ Id, CategoryId, Title, Priority, Description, DueDate, Progress, CreatedDate, CompletedDate }
            );
            
            // Remember to sync the Indexed-DB.
            await database.SyncUnderlyingDatabaseAsync();
            
            return Id != null;
        }
        catch (Exception e)
        {
            // We send exceptions to the Trace listener, this helps us to debug the App.
            Trace.TraceError(e.Message);
            return false;
        }
    }
    
    /// <summary>
    /// This method tries to remove this item from the DB.
    /// </summary>
    /// <returns>true if deletion was successful, otherwise false</returns>
    public async Task<bool> DeleteAsync(DatabaseHelper database)
    {
        try
        {
            // If the ID isn't set, we cannot delete anything.
            if (Id == null)
                return false;
            
            await using var connection = await database.GetOpenConnectionAsync();
            await connection.ExecuteAsync(
                """
                DELETE FROM ToDoItem WHERE Id = @Id;
                """, this
            );
            
            // Remember to sync the Indexed-DB.
            await database.SyncUnderlyingDatabaseAsync();
            
            return true;
        }
        catch
        {
            return false;
        }
    }
}
