namespace Raqeeb.Api.Models;

public class Department
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public List<AppUser> Users { get; set; } = [];

    public List<AiTool> Tools { get; set; } = [];
}
