using AvaAcademico.Data;
using AvaAcademico.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace AvaAcademico.Pages.Certificados;

public class ValidarModel : PageModel
{
    private readonly AvaContext _context;

    public ValidarModel(AvaContext context)
    {
        _context = context;
    }

    [BindProperty(SupportsGet = true)]
    public string? Codigo { get; set; }

    public Certificado? CertificadoEncontrado { get; set; }
    public List<Modulo> ModulosCurso { get; set; } = new();
    public int TotalAulasCurso { get; set; }
    public int TotalLabsCurso { get; set; }
    public int LabsConcluidosCount { get; set; }
    public string AssinaturaDigital { get; set; } = string.Empty;
    public string UrlValidacaoAtual { get; set; } = string.Empty;
    public bool Pesquisou { get; set; }

    public async Task OnGetAsync()
    {
        if (!string.IsNullOrWhiteSpace(Codigo))
        {
            Pesquisou = true;
            var codigoLimpo = Codigo.Trim().ToUpperInvariant();

            CertificadoEncontrado = await _context.Certificados
                .Include(c => c.Usuario)
                .Include(c => c.Curso)
                    .ThenInclude(cur => cur.Modulos)
                        .ThenInclude(m => m.Aulas)
                .FirstOrDefaultAsync(c => c.CodigoAutenticidade == codigoLimpo);

            if (CertificadoEncontrado != null)
            {
                ModulosCurso = CertificadoEncontrado.Curso.Modulos.OrderBy(m => m.Ordem).ToList();
                TotalAulasCurso = ModulosCurso.Sum(m => m.Aulas.Count);
                AssinaturaDigital = EmitirModel.CalcularAssinaturaDigital(CertificadoEncontrado);
                UrlValidacaoAtual = $"{Request.Scheme}://{Request.Host}/Certificados/Validar?codigo={Uri.EscapeDataString(CertificadoEncontrado.CodigoAutenticidade)}";

                var modulosIds = ModulosCurso.Select(m => m.Id).ToList();
                var labsIds = await _context.Laboratorios
                    .Where(l => l.Ativo && l.ModuloId != null && modulosIds.Contains(l.ModuloId.Value))
                    .Select(l => l.Id)
                    .ToListAsync();
                TotalLabsCurso = labsIds.Count;

                if (labsIds.Any())
                {
                    LabsConcluidosCount = await _context.InstanciasLaboratorios
                        .Where(i => i.UsuarioId == CertificadoEncontrado.UsuarioId && i.Resolvido && labsIds.Contains(i.LaboratorioId))
                        .Select(i => i.LaboratorioId)
                        .Distinct()
                        .CountAsync();
                }
            }
        }
    }
}
