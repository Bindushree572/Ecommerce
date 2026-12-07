namespace EcommerceApi.Models
{
    // Any entity that implements this is "soft deleted":
    // a delete only sets IsDeleted = true, the row stays in the database.
    public interface ISoftDelete
    {
        bool IsDeleted { get; set; }
        DateTime? DeletedAt { get; set; }       // UTC, when it was deleted
        string? DeletedBy { get; set; }         // who deleted it (name or email)
    }
}