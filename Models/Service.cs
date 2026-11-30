using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Models;

[Index(nameof(Name), IsUnique = true)]
public class Service
{
    public int ServiceId { get; set; }

    [Required, MaxLength(50)]
    public string Name { get; set; } = "";

    [MaxLength(300)]
    public string? Description { get; set; }

    [Precision(10, 2)]
    public decimal Fee { get; set; }

    public bool IsActive { get; set; }

    public List<ServiceRequest> ServiceRequests { get; set; } = [];
}
