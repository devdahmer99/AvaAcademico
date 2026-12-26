using AvaAcademico.Data;
using AvaAcademico.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace AvaAcademico.Pages;

[Authorize]
public class IndexModel : PageModel
{
    private readonly AvaContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public IndexModel(AvaContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public List<Curso> Cursos { get; set; } = new();
    public AvaAcademico.Models.Assinatura? AssinaturaAtiva { get; set; }
    public List<int> CursosMatriculadosIds { get; set; } = new();

    public Dictionary<int, int> AulasConcluidasPorCurso { get; set; } = new();
    public Dictionary<int, int> ProximaAulaPorCurso { get; set; } = new();
    public Dictionary<int, int> LabsPorCurso { get; set; } = new();

    public Aula? AulaContinuar { get; set; }
    public Curso? CursoContinuar { get; set; }
    public int ProgressoCursoContinuar { get; set; }
    public int AulasConcluidasCursoContinuar { get; set; }
    public int TotalAulasCursoContinuar { get; set; }

    public async Task OnGetAsync()
    {
        var user = await _userManager.GetUserAsync(User);

        Cursos = await _context.Cursos
            .Include(c => c.Modulos)
                .ThenInclude(m => m.Aulas)
            .OrderBy(c => c.Id)
            .ToListAsync();

        var labsAtivos = await _context.Laboratorios
            .Where(l => l.Ativo && l.ModuloId != null)
            .Select(l => l.ModuloId!.Value)
            .ToListAsync();
        var modulosComLab = labsAtivos.ToHashSet();

        foreach (var c in Cursos)
        {
            LabsPorCurso[c.Id] = c.Modulos.Count(m => modulosComLab.Contains(m.Id));
        }

        if (user == null) return;

        AssinaturaAtiva = await _context.Assinaturas
            .Include(a => a.Plano)
            .Where(a => a.UsuarioId == user.Id && a.Status == "Ativa")
            .OrderByDescending(a => a.DataInicio)
            .FirstOrDefaultAsync();

        CursosMatriculadosIds = await _context.Matriculas
            .Where(m => m.UsuarioId == user.Id && m.Status == "Ativa")
            .Select(m => m.CursoId)
            .ToListAsync();

        var progressos = await _context.ProgressosAulas
            .Where(p => p.UsuarioId == user.Id)
            .OrderByDescending(p => p.ConcluidaEm)
            .Select(p => new { p.AulaId, p.ConcluidaEm })
            .ToListAsync();

        var concluidasSet = progressos.Select(p => p.AulaId).ToHashSet();
        var ultimaAulaConcluidaId = progressos.FirstOrDefault()?.AulaId;

        foreach (var curso in Cursos)
        {
            var aulasOrdenadas = curso.Modulos
                .OrderBy(m => m.Ordem)
                .SelectMany(m => m.Aulas.OrderBy(a => a.Ordem))
                .ToList();

            var concluidasCount = aulasOrdenadas.Count(a => concluidasSet.Contains(a.Id));
            AulasConcluidasPorCurso[curso.Id] = concluidasCount;

            // Determina a melhor próxima aula para este curso
            Aula? proxima = null;
            if (ultimaAulaConcluidaId.HasValue)
            {
                var idxUltima = aulasOrdenadas.FindIndex(a => a.Id == ultimaAulaConcluidaId.Value);
                if (idxUltima >= 0)
                {
                    proxima = aulasOrdenadas.Skip(idxUltima + 1).FirstOrDefault(a => !concluidasSet.Contains(a.Id));
                }
            }
            proxima ??= aulasOrdenadas.FirstOrDefault(a => !concluidasSet.Contains(a.Id)) ?? aulasOrdenadas.FirstOrDefault();

            if (proxima != null)
            {
                ProximaAulaPorCurso[curso.Id] = proxima.Id;
            }

            // Define o curso/aula destaque para o banner "Continuar de onde parei"
            bool temAcesso = CursosMatriculadosIds.Contains(curso.Id) || User.IsInRole("Administrador");
            if (temAcesso && proxima != null && (AulaContinuar == null || (ultimaAulaConcluidaId.HasValue && aulasOrdenadas.Any(a => a.Id == ultimaAulaConcluidaId.Value))))
            {
                AulaContinuar = proxima;
                CursoContinuar = curso;
                AulasConcluidasCursoContinuar = concluidasCount;
                TotalAulasCursoContinuar = aulasOrdenadas.Count;
                ProgressoCursoContinuar = aulasOrdenadas.Count > 0
                    ? (int)Math.Round((double)concluidasCount / aulasOrdenadas.Count * 100)
                    : 0;
            }
        }
    }
}
