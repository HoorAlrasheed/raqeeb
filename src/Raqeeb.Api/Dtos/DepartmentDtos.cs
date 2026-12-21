using System.ComponentModel.DataAnnotations;

namespace Raqeeb.Api.Dtos;

public record CreateDepartmentRequest(
    [Required, StringLength(80, MinimumLength = 2)] string Name);

public record DepartmentResponse(int Id, string Name);
