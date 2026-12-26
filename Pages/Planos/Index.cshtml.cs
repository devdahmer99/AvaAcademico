using AvaAcademico.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace AvaAcademico.Pages.Planos;

[Authorize(Roles = "Administrador")]
public class IndexModel : PageModel
{
    public List<Plano> Planos { get; set; } = new();
    public AvaAcademico.Models.Assinatura? AssinaturaAtual { get; set; }

    public IActionResult OnGet() => NotFound();
}
