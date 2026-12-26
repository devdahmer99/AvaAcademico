using AvaAcademico.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace AvaAcademico.Pages.Assinatura;

[Authorize(Roles = "Administrador")]
public class CheckoutModel : PageModel
{
    public Plano Plano { get; set; } = null!;
    public ConfiguracaoPagamento ConfiguracaoPagamento { get; set; } = null!;
    public string PixCopiaECola { get; set; } = string.Empty;
    public string QrCodeUrl { get; set; } = string.Empty;

    [BindProperty] public int PlanoId { get; set; }
    [BindProperty] public string MetodoEscolhido { get; set; } = "Pix";
    [BindProperty] public CartaoInputModel InputCartao { get; set; } = new();

    public class CartaoInputModel
    {
        public string? NumeroCartao { get; set; }
        public string? NomeTitular { get; set; }
        public string? Validade { get; set; }
        public string? CVV { get; set; }
        public int Parcelas { get; set; } = 1;
    }

    public IActionResult OnGet(int planoId) => NotFound();
    public IActionResult OnPostConfirmarPagamento() => NotFound();
}
