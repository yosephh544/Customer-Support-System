using System.ComponentModel.DataAnnotations;

namespace Infrustructure.Models;

/// <summary>The last ticket number handed out for one month (Period is yyMM).</summary>
public class TicketNumberCounter
{
    [Key]
    [MaxLength(20)]
    public string Period { get; set; } = string.Empty;

    public int LastValue { get; set; }
}
