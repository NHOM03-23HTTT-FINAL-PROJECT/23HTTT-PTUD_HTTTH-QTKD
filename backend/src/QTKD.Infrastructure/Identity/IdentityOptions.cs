using System.ComponentModel.DataAnnotations;

namespace QTKD.Infrastructure.Identity;

public sealed class DatabaseOptions
{
    [Required] public string Identity { get; set; } = "";
}
