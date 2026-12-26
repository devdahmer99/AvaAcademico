using AvaAcademico.Data;
using AvaAcademico.Models;
using AvaAcademico.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace AvaAcademico.Pages.Laboratorios;

[Authorize]
public class IndexModel : PageModel
{
    private readonly AvaContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IDockerService _dockerService;
    private readonly IGamificacaoService _gamificacaoService;

    public IndexModel(
        AvaContext context,
        UserManager<ApplicationUser> userManager,
        IDockerService dockerService,
        IGamificacaoService gamificacaoService)
    {
        _context = context;
        _userManager = userManager;
        _dockerService = dockerService;
        _gamificacaoService = gamificacaoService;
    }

    public List<Laboratorio> Laboratorios { get; set; } = new();
    public HashSet<int> LabsResolvidosIds { get; set; } = new();
    public InstanciaLaboratorio? InstanciaAtiva { get; set; }
    public bool RunnerDisponivel { get; set; } = true;
    public int TotalLabs { get; set; }
    public int LabsConcluidosCount { get; set; }
    public int PercentualConcluido { get; set; }
    public string AlunoNomeCompleto { get; set; } = string.Empty;
    public string AlunoPatente { get; set; } = string.Empty;

    [BindProperty]
    public string? FlagSubmissao { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return RedirectToPage("/Conta/Login");

        AlunoNomeCompleto = user.NomeCompleto ?? user.UserName ?? "Aluno";
        var nivelInfo = GamificacaoService.CalcularNivel(user.PontosXp);
        AlunoPatente = $"Nível {nivelInfo.Nivel} • {nivelInfo.Titulo}";

        Laboratorios = await _context.Laboratorios
            .Include(l => l.Modulo)
                .ThenInclude(m => m!.Curso)
            .Where(l => l.Ativo)
            .OrderBy(l => l.Modulo != null ? l.Modulo.Ordem : 999)
            .ThenBy(l => l.Id)
            .ToListAsync();

        TotalLabs = Laboratorios.Count;

        var resolvidos = await _context.InstanciasLaboratorios
            .Where(i => i.UsuarioId == user.Id && i.Resolvido)
            .Select(i => i.LaboratorioId)
            .Distinct()
            .ToListAsync();

        LabsResolvidosIds = resolvidos.ToHashSet();
        LabsConcluidosCount = Laboratorios.Count(l => LabsResolvidosIds.Contains(l.Id));
        PercentualConcluido = TotalLabs > 0 ? (int)Math.Round((double)LabsConcluidosCount / TotalLabs * 100) : 0;

        RunnerDisponivel = await _dockerService.IsDockerDisponivelAsync();

        InstanciaAtiva = await _context.InstanciasLaboratorios
            .Include(i => i.Laboratorio)
                .ThenInclude(l => l.Modulo)
            .Where(i => i.UsuarioId == user.Id && i.Status == "Executando" && i.ExpiraEm > DateTime.UtcNow)
            .OrderByDescending(i => i.IniciadoEm)
            .FirstOrDefaultAsync();

        if (InstanciaAtiva != null && RunnerDisponivel)
        {
            bool rodando = await _dockerService.IsContainerExecutandoAsync(InstanciaAtiva.ContainerId);
            if (!rodando)
            {
                InstanciaAtiva.Status = "Finalizado";
                await _context.SaveChangesAsync();
                InstanciaAtiva = null;
            }
        }

        return Page();
    }

    public async Task<IActionResult> OnPostIniciarLabAsync(int labId)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return RedirectToPage("/Conta/Login");

        var lab = await _context.Laboratorios.FindAsync(labId);
        if (lab == null || !lab.Ativo)
        {
            TempData["MensagemErro"] = "Laboratório não encontrado ou inativo.";
            return RedirectToPage();
        }

        var resultado = await _dockerService.IniciarLaboratorioAsync(lab, user.Id);
        if (resultado.Sucesso)
        {
            TempData["MensagemSucesso"] = $"Laboratório \"{lab.Titulo}\" iniciado com sucesso na porta {resultado.PortaHost}! Conecte via WireGuard VPN.";
        }
        else
        {
            TempData["MensagemErro"] = resultado.Mensagem;
        }

        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostPararLabAsync(int instanciaId)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return RedirectToPage("/Conta/Login");

        var instancia = await _context.InstanciasLaboratorios.FindAsync(instanciaId);
        if (instancia != null && instancia.UsuarioId == user.Id)
        {
            await _dockerService.PararLaboratorioAsync(instancia.ContainerId);
            TempData["MensagemSucesso"] = "Laboratório encerrado com sucesso! Recursos liberados no servidor.";
        }

        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostEstenderTempoLabAsync(int instanciaId)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return RedirectToPage("/Conta/Login");

        var instancia = await _context.InstanciasLaboratorios.FindAsync(instanciaId);
        if (instancia != null && instancia.UsuarioId == user.Id && instancia.Status == "Executando")
        {
            var limiteMaximo = instancia.IniciadoEm.AddHours(3);
            if (instancia.ExpiraEm >= limiteMaximo)
            {
                TempData["MensagemErro"] = "Limite máximo de extensão (3 horas) atingido para esta instância.";
            }
            else
            {
                var novaExpiracao = instancia.ExpiraEm.AddMinutes(30);
                instancia.ExpiraEm = novaExpiracao > limiteMaximo ? limiteMaximo : novaExpiracao;
                await _context.SaveChangesAsync();
                TempData["MensagemSucesso"] = "Tempo do laboratório estendido em +30 minutos!";
            }
        }

        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostSubmeterFlagAsync(int instanciaId)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return RedirectToPage("/Conta/Login");

        var instancia = await _context.InstanciasLaboratorios
            .Include(i => i.Laboratorio)
            .FirstOrDefaultAsync(i => i.Id == instanciaId && i.UsuarioId == user.Id);

        if (instancia == null || instancia.Laboratorio == null)
        {
            TempData["MensagemErro"] = "Instância de laboratório não encontrada.";
            return RedirectToPage();
        }

        if (string.IsNullOrWhiteSpace(FlagSubmissao))
        {
            TempData["MensagemErro"] = "Digite a flag antes de validar.";
            return RedirectToPage();
        }

        var flagEsperada = instancia.Laboratorio.Flag?.Trim() ?? "";
        var flagInformada = FlagSubmissao.Trim();

        if (instancia.Resolvido || await _context.InstanciasLaboratorios.AnyAsync(i => i.LaboratorioId == instancia.LaboratorioId && i.UsuarioId == user.Id && i.Resolvido))
        {
            TempData["MensagemSucesso"] = "Você já concluiu este laboratório anteriormente.";
            return RedirectToPage();
        }

        if (!string.IsNullOrEmpty(flagEsperada) && string.Equals(flagInformada, flagEsperada, StringComparison.OrdinalIgnoreCase))
        {
            instancia.Resolvido = true;
            instancia.ResolvidoEm = DateTime.UtcNow;
            instancia.FlagSubmetida = flagInformada;
            await _context.SaveChangesAsync();

            var resultadoLab = await _gamificacaoService.ProcessarConclusaoLaboratorioAsync(user.Id, instancia.LaboratorioId);

            if (resultadoLab.ConquistaDesbloqueada != null)
            {
                TempData["LabConcluidoNome"] = instancia.Laboratorio.Titulo;
                TempData["BadgeTitulo"] = resultadoLab.ConquistaDesbloqueada.Titulo;
                TempData["BadgeDescricao"] = resultadoLab.ConquistaDesbloqueada.Descricao;
                TempData["BadgeIcone"] = resultadoLab.ConquistaDesbloqueada.Icone;
                TempData["BadgeCor"] = resultadoLab.ConquistaDesbloqueada.CorDestaque;
                TempData["BadgeXp"] = resultadoLab.XpGanho;
                TempData["Nivel"] = resultadoLab.Nivel;
                TempData["SubiuDeNivel"] = resultadoLab.SubiuDeNivel;
            }

            var extrasCount = Math.Max(0, resultadoLab.ConquistasDesbloqueadas.Count - 1);
            var extrasMsg = extrasCount > 0 ? $" (+{extrasCount} marco extra desbloqueado!)" : "";
            TempData["MensagemSucesso"] = $"Flag validada com sucesso! +{resultadoLab.XpGanho} XP e novo emblema de laboratório desbloqueado{extrasMsg}";
        }
        else
        {
            TempData["MensagemErro"] = "Flag incorreta! Revise o ambiente e tente novamente.";
        }

        return RedirectToPage();
    }
}
