using AvaAcademico.Data;
using AvaAcademico.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace AvaAcademico.Pages.Cursos;

[Authorize]
public class DetalhesModel : PageModel
{
    private readonly AvaContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public DetalhesModel(AvaContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public Curso Curso { get; set; } = null!;
    public bool IsMatriculado { get; set; }
    public List<int> AulasConcluidasIds { get; set; } = new();
    public int PercentualProgresso { get; set; }
    public bool Concluido100PorCento { get; set; }
    public Certificado? CertificadoExistente { get; set; }

    public Aula? ProximaAulaRecomendada { get; set; }
    public HashSet<int> ModulosComLabIds { get; set; } = new();
    public HashSet<int> ModulosLabResolvidoIds { get; set; } = new();
    public int TotalLabsCurso { get; set; }
    public int LabsResolvidosCount { get; set; }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return RedirectToPage("/Conta/Login");

        Curso = await _context.Cursos
            .Include(c => c.Modulos)
                .ThenInclude(m => m.Aulas)
            .FirstOrDefaultAsync(c => c.Id == id) ?? null!;

        if (Curso == null) return NotFound();

        // 1. Verifica matrícula
        IsMatriculado = await _context.Matriculas
            .AnyAsync(m => m.UsuarioId == user.Id && m.CursoId == id && m.Status == "Ativa");

        if (User.IsInRole("Administrador"))
        {
            IsMatriculado = true;
        }

        // 2. Progresso individual e próxima aula recomendada
        var aulasOrdenadas = Curso.Modulos
            .OrderBy(m => m.Ordem)
            .SelectMany(m => m.Aulas.OrderBy(a => a.Ordem))
            .ToList();

        var todasAulasIds = aulasOrdenadas.Select(a => a.Id).ToList();
        if (todasAulasIds.Any())
        {
            var progressos = await _context.ProgressosAulas
                .Where(p => p.UsuarioId == user.Id && todasAulasIds.Contains(p.AulaId))
                .OrderByDescending(p => p.ConcluidaEm)
                .Select(p => p.AulaId)
                .ToListAsync();

            AulasConcluidasIds = progressos;
            var concluidasSet = progressos.ToHashSet();

            PercentualProgresso = (int)Math.Round((double)AulasConcluidasIds.Count / todasAulasIds.Count * 100);
            Concluido100PorCento = AulasConcluidasIds.Count >= todasAulasIds.Count;

            if (progressos.Any())
            {
                var idxUltima = aulasOrdenadas.FindIndex(a => a.Id == progressos[0]);
                if (idxUltima >= 0)
                {
                    ProximaAulaRecomendada = aulasOrdenadas.Skip(idxUltima + 1).FirstOrDefault(a => !concluidasSet.Contains(a.Id));
                }
            }
            ProximaAulaRecomendada ??= aulasOrdenadas.FirstOrDefault(a => !concluidasSet.Contains(a.Id)) ?? aulasOrdenadas.FirstOrDefault();
        }

        // 3. Laboratórios VPN vinculados aos módulos deste curso
        var modulosIds = Curso.Modulos.Select(m => m.Id).ToList();
        var labs = await _context.Laboratorios
            .Where(l => l.Ativo && l.ModuloId != null && modulosIds.Contains(l.ModuloId.Value))
            .Select(l => new { l.Id, ModuloId = l.ModuloId!.Value })
            .ToListAsync();

        ModulosComLabIds = labs.Select(l => l.ModuloId).ToHashSet();
        TotalLabsCurso = ModulosComLabIds.Count;

        if (labs.Any())
        {
            var labIds = labs.Select(l => l.Id).ToList();
            var labIdsResolvidos = await _context.InstanciasLaboratorios
                .Where(i => i.UsuarioId == user.Id && i.Resolvido && labIds.Contains(i.LaboratorioId))
                .Select(i => i.LaboratorioId)
                .Distinct()
                .ToListAsync();
            var resolvidosSet = labIdsResolvidos.ToHashSet();

            ModulosLabResolvidoIds = labs
                .Where(l => resolvidosSet.Contains(l.Id))
                .Select(l => l.ModuloId)
                .ToHashSet();
            LabsResolvidosCount = ModulosLabResolvidoIds.Count;
        }

        CertificadoExistente = await _context.Certificados
            .FirstOrDefaultAsync(c => c.UsuarioId == user.Id && c.CursoId == id);

        return Page();
    }

    public async Task<IActionResult> OnPostMatricularAsync(int id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return RedirectToPage("/Conta/Login");

        var jaMatriculado = await _context.Matriculas
            .AnyAsync(m => m.UsuarioId == user.Id && m.CursoId == id);

        if (!jaMatriculado)
        {
            _context.Matriculas.Add(new MatriculaCurso
            {
                UsuarioId = user.Id,
                CursoId = id,
                DataMatricula = DateTime.UtcNow,
                Status = "Ativa"
            });
            await _context.SaveChangesAsync();
            TempData["MensagemSucesso"] = "Matrícula realizada com sucesso! Bons estudos!";
        }

        return RedirectToPage(new { id = id });
    }
}
