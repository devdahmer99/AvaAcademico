using System.Security.Cryptography;
using System.Text;
using AvaAcademico.Data;
using AvaAcademico.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace AvaAcademico.Pages.Certificados;

[Authorize]
public class EmitirModel : PageModel
{
    private readonly AvaContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public EmitirModel(AvaContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public Certificado Certificado { get; set; } = null!;
    public ApplicationUser Aluno { get; set; } = null!;
    public Curso Curso { get; set; } = null!;
    public List<Modulo> ModulosOrdenados { get; set; } = new();
    public int TotalAulas { get; set; }
    public int TotalLabsCurso { get; set; }
    public int LabsConcluidosCount { get; set; }
    public string AssinaturaDigital { get; set; } = string.Empty;
    public string UrlValidacaoPublica { get; set; } = string.Empty;

    public static string CalcularAssinaturaDigital(Certificado cert)
    {
        var payload = $"EJ-ACADEMY|{cert.CodigoAutenticidade}|{cert.UsuarioId}|{cert.CursoId}|{cert.CargaHorariaHoras}|{cert.DataEmissao:yyyy-MM-ddTHH:mm:ssZ}";
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        var hex = Convert.ToHexString(bytes)[..16];
        return $"{hex[..4]}-{hex[4..8]}-{hex[8..12]}-{hex[12..16]}";
    }

    public async Task<IActionResult> OnGetAsync(int cursoId)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return RedirectToPage("/Conta/Login");

        Aluno = user;

        Curso = await _context.Cursos
            .Include(c => c.Modulos)
                .ThenInclude(m => m.Aulas)
            .FirstOrDefaultAsync(c => c.Id == cursoId) ?? null!;

        if (Curso == null) return NotFound("Curso não encontrado.");

        ModulosOrdenados = Curso.Modulos.OrderBy(m => m.Ordem).ToList();
        var todasAulasIds = ModulosOrdenados.SelectMany(m => m.Aulas).Select(a => a.Id).ToList();
        TotalAulas = todasAulasIds.Count;

        if (!todasAulasIds.Any())
        {
            return BadRequest("Este curso ainda não possui aulas cadastradas.");
        }

        var aulasConcluidasCount = await _context.ProgressosAulas
            .Where(p => p.UsuarioId == user.Id && todasAulasIds.Contains(p.AulaId))
            .CountAsync();

        bool isConcluido = aulasConcluidasCount >= todasAulasIds.Count;
        bool isAdmin = User.IsInRole("Administrador");

        if (!isConcluido && !isAdmin)
        {
            TempData["MensagemErro"] = "Você precisa concluir 100% das aulas deste curso para desbloquear seu certificado.";
            return RedirectToPage("/Cursos/Detalhes", new { id = cursoId });
        }

        var cargaReal = Curso.CargaHorariaHoras > 0 ? Curso.CargaHorariaHoras : 40;
        var cert = await _context.Certificados
            .FirstOrDefaultAsync(c => c.UsuarioId == user.Id && c.CursoId == cursoId);

        if (cert == null)
        {
            var codigoUnico = $"EJ-{DateTime.UtcNow.Year}-{Guid.NewGuid().ToString("N")[..8].ToUpper()}";
            cert = new Certificado
            {
                UsuarioId = user.Id,
                CursoId = cursoId,
                CodigoAutenticidade = codigoUnico,
                CargaHorariaHoras = cargaReal,
                DataEmissao = DateTime.UtcNow
            };

            _context.Certificados.Add(cert);
            await _context.SaveChangesAsync();
        }
        else if (cert.CargaHorariaHoras != cargaReal && Curso.CargaHorariaHoras > 0)
        {
            cert.CargaHorariaHoras = cargaReal;
            await _context.SaveChangesAsync();
        }

        // Contagem de laboratórios práticos concluídos no curso
        var modulosIds = ModulosOrdenados.Select(m => m.Id).ToList();
        var labsIds = await _context.Laboratorios
            .Where(l => l.Ativo && l.ModuloId != null && modulosIds.Contains(l.ModuloId.Value))
            .Select(l => l.Id)
            .ToListAsync();
        TotalLabsCurso = labsIds.Count;

        if (labsIds.Any())
        {
            LabsConcluidosCount = await _context.InstanciasLaboratorios
                .Where(i => i.UsuarioId == user.Id && i.Resolvido && labsIds.Contains(i.LaboratorioId))
                .Select(i => i.LaboratorioId)
                .Distinct()
                .CountAsync();
        }

        Certificado = cert;
        AssinaturaDigital = CalcularAssinaturaDigital(cert);
        UrlValidacaoPublica = $"{Request.Scheme}://{Request.Host}/Certificados/Validar?codigo={Uri.EscapeDataString(cert.CodigoAutenticidade)}";

        return Page();
    }
}
