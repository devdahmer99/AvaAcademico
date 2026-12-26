using AvaAcademico.Data;
using AvaAcademico.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.IO;

namespace AvaAcademico.Pages.Aulas;

[Authorize]
public class AssistirModel : PageModel
{
    private readonly AvaContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IWebHostEnvironment _env;
    private readonly AvaAcademico.Services.IDockerService _dockerService;
    private readonly AvaAcademico.Services.IGamificacaoService _gamificacaoService;

    public AssistirModel(
        AvaContext context,
        UserManager<ApplicationUser> userManager,
        IWebHostEnvironment env,
        AvaAcademico.Services.IDockerService dockerService,
        AvaAcademico.Services.IGamificacaoService gamificacaoService)
    {
        _context = context;
        _userManager = userManager;
        _env = env;
        _dockerService = dockerService;
        _gamificacaoService = gamificacaoService;
    }

    public Laboratorio? LaboratorioDisponivel { get; set; }
    public InstanciaLaboratorio? InstanciaAtiva { get; set; }
    public bool LabResolvidoPorMim { get; set; }
    public bool DockerDisponivel { get; set; } = true;

    [BindProperty]
    public string? FlagSubmissao { get; set; }

    [BindProperty]
    public string? ConteudoAnotacao { get; set; }

    public AnotacaoAula? MinhaAnotacao { get; set; }

    public Aula AulaAtual { get; set; } = null!;
    public Curso CursoAtual { get; set; } = null!;
    public Aula? ProximaAula { get; set; }
    public Aula? AulaAnterior { get; set; }
    public string AlunoNomeCompleto { get; set; } = string.Empty;
    public string AlunoPatente { get; set; } = string.Empty;

    public List<int> AulasConcluidasIds { get; set; } = new();

    public bool IsConcluidaPorMim { get; set; }
    public int TotalAulasCurso { get; set; }
    public int MinhasAulasConcluidasCount { get; set; }
    public int PercentualProgresso { get; set; }
    public bool Curso100PorCentoConcluido { get; set; }

    public List<DuvidaAula> Duvidas { get; set; } = new();

    [BindProperty]
    public NovaDuvidaInputModel NovaDuvida { get; set; } = new();

    [BindProperty]
    public NovaRespostaDuvidaInputModel NovaRespostaDuvida { get; set; } = new();

    public class NovaDuvidaInputModel
    {
        public string Pergunta { get; set; } = string.Empty;
        public int? MinutoVideo { get; set; }
    }

    public class NovaRespostaDuvidaInputModel
    {
        public int DuvidaId { get; set; }
        public string Resposta { get; set; } = string.Empty;
    }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return RedirectToPage("/Conta/Login");

        AlunoNomeCompleto = user.NomeCompleto ?? user.UserName ?? "Aluno";
        var nivelAtual = AvaAcademico.Services.GamificacaoService.CalcularNivel(user.PontosXp);
        AlunoPatente = $"Nível {nivelAtual.Nivel} • {nivelAtual.Titulo}";

        AulaAtual = await _context.Aulas
            .Include(a => a.Modulo)
            .FirstOrDefaultAsync(a => a.Id == id) ?? null!;

        if (AulaAtual == null || AulaAtual.Modulo == null) return NotFound();

        CursoAtual = await _context.Cursos
            .Include(c => c.Modulos)
                .ThenInclude(m => m.Aulas)
            .FirstOrDefaultAsync(c => c.Id == AulaAtual.Modulo.CursoId) ?? null!;

        if (CursoAtual == null) return NotFound();

        if (!User.IsInRole("Administrador"))
        {
            var matriculado = await _context.Matriculas
                .AnyAsync(m => m.UsuarioId == user.Id && m.CursoId == CursoAtual.Id && m.Status == "Ativa");
            if (!matriculado)
            {
                TempData["MensagemErro"] = "Você precisa estar matriculado neste curso para acessar as aulas.";
                return RedirectToPage("/Cursos/Detalhes", new { id = CursoAtual.Id });
            }
        }

        // Determina aula anterior e próxima do curso
        var todasAulasOrdenadas = CursoAtual.Modulos
            .OrderBy(m => m.Ordem)
            .SelectMany(m => m.Aulas.OrderBy(a => a.Ordem))
            .ToList();

        var currentIndex = todasAulasOrdenadas.FindIndex(a => a.Id == AulaAtual.Id);
        if (currentIndex >= 0 && currentIndex < todasAulasOrdenadas.Count - 1)
        {
            ProximaAula = todasAulasOrdenadas[currentIndex + 1];
        }
        if (currentIndex > 0)
        {
            AulaAnterior = todasAulasOrdenadas[currentIndex - 1];
        }

        // 1. Carrega progresso individual do aluno
        AulasConcluidasIds = await _context.ProgressosAulas
            .Where(p => p.UsuarioId == user.Id)
            .Select(p => p.AulaId)
            .ToListAsync();

        IsConcluidaPorMim = AulasConcluidasIds.Contains(AulaAtual.Id);

        var todasAulasIds = todasAulasOrdenadas.Select(a => a.Id).ToList();
        TotalAulasCurso = todasAulasIds.Count;
        MinhasAulasConcluidasCount = todasAulasIds.Count(aId => AulasConcluidasIds.Contains(aId));
        PercentualProgresso = TotalAulasCurso > 0 ? (int)Math.Round((double)MinhasAulasConcluidasCount / TotalAulasCurso * 100) : 0;
        Curso100PorCentoConcluido = TotalAulasCurso > 0 && MinhasAulasConcluidasCount >= TotalAulasCurso;

        // 2. Carrega Dúvidas da Aula
        Duvidas = await _context.DuvidasAulas
            .Include(d => d.Usuario)
            .Include(d => d.Respostas)
                .ThenInclude(r => r.Usuario)
            .Where(d => d.AulaId == id)
            .OrderByDescending(d => d.CriadoEm)
            .ToListAsync();

        // 3. Carrega anotação pessoal do aluno para esta aula
        MinhaAnotacao = await _context.AnotacoesAulas
            .FirstOrDefaultAsync(a => a.AulaId == id && a.UsuarioId == user.Id);
        ConteudoAnotacao = MinhaAnotacao?.Conteudo ?? string.Empty;

        return Page();
    }

    public async Task<IActionResult> OnPostIniciarLabAsync(int id, int labId)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return RedirectToPage("/Conta/Login");

        AlunoNomeCompleto = user.NomeCompleto ?? user.UserName ?? "Aluno";
        var nivelAtual = AvaAcademico.Services.GamificacaoService.CalcularNivel(user.PontosXp);
        AlunoPatente = $"Nível {nivelAtual.Nivel} • {nivelAtual.Titulo}";

        var lab = await _context.Laboratorios.FindAsync(labId);
        if (lab == null || !lab.Ativo)
        {
            TempData["MensagemErro"] = "Laboratório não encontrado ou inativo.";
            return RedirectToPage(new { id = id });
        }

        var resultado = await _dockerService.IniciarLaboratorioAsync(lab, user.Id);
        if (resultado.Sucesso)
        {
            TempData["MensagemSucesso"] = $"Laboratório iniciado com sucesso na porta {resultado.PortaHost}! Alvo pronto para teste.";
        }
        else
        {
            TempData["MensagemErro"] = resultado.Mensagem;
        }

        return RedirectToPage(new { id = id });
    }

    public async Task<IActionResult> OnPostPararLabAsync(int id, int instanciaId)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return RedirectToPage("/Conta/Login");

        AlunoNomeCompleto = user.NomeCompleto ?? user.UserName ?? "Aluno";
        var nivelAtual = AvaAcademico.Services.GamificacaoService.CalcularNivel(user.PontosXp);
        AlunoPatente = $"Nível {nivelAtual.Nivel} • {nivelAtual.Titulo}";

        var instancia = await _context.InstanciasLaboratorios.FindAsync(instanciaId);
        if (instancia != null && instancia.UsuarioId == user.Id)
        {
            await _dockerService.PararLaboratorioAsync(instancia.ContainerId);
            TempData["MensagemSucesso"] = "Laboratório encerrado com sucesso! Os recursos do computador foram liberados.";
        }

        return RedirectToPage(new { id = id });
    }

    public async Task<IActionResult> OnPostSubmeterFlagAsync(int id, int instanciaId)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return RedirectToPage("/Conta/Login");

        AlunoNomeCompleto = user.NomeCompleto ?? user.UserName ?? "Aluno";
        var nivelAtual = AvaAcademico.Services.GamificacaoService.CalcularNivel(user.PontosXp);
        AlunoPatente = $"Nível {nivelAtual.Nivel} • {nivelAtual.Titulo}";

        var instancia = await _context.InstanciasLaboratorios
            .Include(i => i.Laboratorio)
            .FirstOrDefaultAsync(i => i.Id == instanciaId && i.UsuarioId == user.Id);

        if (instancia == null || instancia.Laboratorio == null)
        {
            TempData["MensagemErro"] = "Instância de laboratório não encontrada.";
            return RedirectToPage(new { id = id });
        }

        if (string.IsNullOrWhiteSpace(FlagSubmissao))
        {
            TempData["MensagemErro"] = "Digite a flag capturada antes de submeter.";
            return RedirectToPage(new { id = id });
        }

        var flagEsperada = instancia.Laboratorio.Flag?.Trim() ?? "";
        var flagInformada = FlagSubmissao.Trim();

        if (instancia.Resolvido || await _context.InstanciasLaboratorios.AnyAsync(i => i.LaboratorioId == instancia.LaboratorioId && i.UsuarioId == user.Id && i.Resolvido))
        {
            TempData["MensagemSucesso"] = "Você já concluiu este laboratório anteriormente.";
            return RedirectToPage(new { id = id });
        }

        if (!string.IsNullOrEmpty(flagEsperada) && string.Equals(flagInformada, flagEsperada, StringComparison.OrdinalIgnoreCase))
        {
            instancia.Resolvido = true;
            instancia.ResolvidoEm = DateTime.UtcNow;
            instancia.FlagSubmetida = flagInformada;
            await _context.SaveChangesAsync();

            // Gamificação: Credita XP do laboratório, desbloqueia badge individual do lab e marcos de labs
            var resultadoLab = await _gamificacaoService.ProcessarConclusaoLaboratorioAsync(user.Id, instancia.LaboratorioId);

            if (resultadoLab.ConquistaDesbloqueada != null)
            {
                TempData["ModuloConcluidoNome"] = instancia.Laboratorio.Titulo;
                TempData["ConquistaTipo"] = "Laboratório VPN Concluído!";
                TempData["BadgeTitulo"] = resultadoLab.ConquistaDesbloqueada.Titulo;
                TempData["BadgeDescricao"] = resultadoLab.ConquistaDesbloqueada.Descricao;
                TempData["BadgeIcone"] = resultadoLab.ConquistaDesbloqueada.Icone;
                TempData["BadgeCor"] = resultadoLab.ConquistaDesbloqueada.CorDestaque;
                TempData["BadgeXp"] = resultadoLab.XpGanho;
                TempData["XpTotal"] = resultadoLab.XpTotal;
                TempData["Nivel"] = resultadoLab.Nivel;
                TempData["TituloNivel"] = resultadoLab.TituloNivel;
                TempData["SubiuDeNivel"] = resultadoLab.SubiuDeNivel;
            }

            var extrasCount = Math.Max(0, resultadoLab.ConquistasDesbloqueadas.Count - 1);
            var extrasMsg = extrasCount > 0 ? $" (+{extrasCount} marco extra desbloqueado!)" : "";
            TempData["MensagemSucesso"] = $"Flag validada com sucesso! +{resultadoLab.XpGanho} XP e novo emblema de laboratório desbloqueado{extrasMsg}";
        }
        else
        {
            TempData["MensagemErro"] = "❌ Flag incorreta! Continue explorando o alvo e tente novamente.";
        }

        return RedirectToPage(new { id = id });
    }

    public async Task<IActionResult> OnPostEstenderTempoLabAsync(int id, int instanciaId)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return RedirectToPage("/Conta/Login");

        AlunoNomeCompleto = user.NomeCompleto ?? user.UserName ?? "Aluno";
        var nivelAtual = AvaAcademico.Services.GamificacaoService.CalcularNivel(user.PontosXp);
        AlunoPatente = $"Nível {nivelAtual.Nivel} • {nivelAtual.Titulo}";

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

        return RedirectToPage(new { id = id });
    }

    public async Task<IActionResult> OnPostMarcarConcluidaAsync(int id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return RedirectToPage("/Conta/Login");

        AlunoNomeCompleto = user.NomeCompleto ?? user.UserName ?? "Aluno";
        var nivelAtual = AvaAcademico.Services.GamificacaoService.CalcularNivel(user.PontosXp);
        AlunoPatente = $"Nível {nivelAtual.Nivel} • {nivelAtual.Titulo}";

        var jaExiste = await _context.ProgressosAulas
            .AnyAsync(p => p.UsuarioId == user.Id && p.AulaId == id);

        if (!jaExiste)
        {
            _context.ProgressosAulas.Add(new ProgressoAula
            {
                UsuarioId = user.Id,
                AulaId = id,
                ConcluidaEm = DateTime.UtcNow
            });
            await _context.SaveChangesAsync();

            var gamif = await _gamificacaoService.ProcessarConclusaoAulaAsync(user.Id, id);

            if (gamif.ModuloConcluido && gamif.ConquistaDesbloqueada != null)
            {
                TempData["ModuloConcluidoNome"] = gamif.NomeModuloConcluido;
                TempData["BadgeTitulo"] = gamif.ConquistaDesbloqueada.Titulo;
                TempData["BadgeDescricao"] = gamif.ConquistaDesbloqueada.Descricao;
                TempData["BadgeIcone"] = gamif.ConquistaDesbloqueada.Icone;
                TempData["BadgeCor"] = gamif.ConquistaDesbloqueada.CorDestaque;
                TempData["BadgeXp"] = gamif.ConquistaDesbloqueada.XpRecompensa;
                TempData["XpTotal"] = gamif.XpTotal;
                TempData["Nivel"] = gamif.Nivel;
                TempData["TituloNivel"] = gamif.TituloNivel;
                TempData["SubiuDeNivel"] = gamif.SubiuDeNivel;
            }
            else
            {
                TempData["MensagemSucesso"] = $"Aula marcada como concluída! +{gamif.XpGanho} XP adicionado ao seu perfil.";
            }
        }

        return RedirectToPage(new { id = id });
    }

    public async Task<IActionResult> OnPostMarcarConcluidaAjaxAsync(int id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return new StatusCodeResult(401);

        var jaExiste = await _context.ProgressosAulas
            .AnyAsync(p => p.UsuarioId == user.Id && p.AulaId == id);

        if (!jaExiste)
        {
            _context.ProgressosAulas.Add(new ProgressoAula
            {
                UsuarioId = user.Id,
                AulaId = id,
                ConcluidaEm = DateTime.UtcNow
            });
            await _context.SaveChangesAsync();

            var gamif = await _gamificacaoService.ProcessarConclusaoAulaAsync(user.Id, id);

            return new JsonResult(new
            {
                success = true,
                moduloConcluido = gamif.ModuloConcluido,
                nomeModulo = gamif.NomeModuloConcluido,
                badge = gamif.ConquistaDesbloqueada != null ? new
                {
                    titulo = gamif.ConquistaDesbloqueada.Titulo,
                    descricao = gamif.ConquistaDesbloqueada.Descricao,
                    icone = gamif.ConquistaDesbloqueada.Icone,
                    cor = gamif.ConquistaDesbloqueada.CorDestaque,
                    xp = gamif.ConquistaDesbloqueada.XpRecompensa
                } : null,
                xpGanho = gamif.XpGanho,
                xpTotal = gamif.XpTotal,
                nivel = gamif.Nivel,
                tituloNivel = gamif.TituloNivel,
                subiuDeNivel = gamif.SubiuDeNivel
            });
        }

        return new JsonResult(new { success = true, jaConcluida = true });
    }

    public async Task<IActionResult> OnPostEnviarDuvidaAsync(int id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return RedirectToPage("/Conta/Login");

        AlunoNomeCompleto = user.NomeCompleto ?? user.UserName ?? "Aluno";
        var nivelAtual = AvaAcademico.Services.GamificacaoService.CalcularNivel(user.PontosXp);
        AlunoPatente = $"Nível {nivelAtual.Nivel} • {nivelAtual.Titulo}";

        if (string.IsNullOrWhiteSpace(NovaDuvida.Pergunta))
        {
            TempData["MensagemErro"] = "Digite sua dúvida antes de enviar.";
            return RedirectToPage(new { id = id });
        }

        var duvida = new DuvidaAula
        {
            AulaId = id,
            UsuarioId = user.Id,
            Pergunta = NovaDuvida.Pergunta.Trim(),
            MinutoVideo = NovaDuvida.MinutoVideo,
            CriadoEm = DateTime.UtcNow
        };

        _context.DuvidasAulas.Add(duvida);
        await _context.SaveChangesAsync();

        TempData["MensagemSucesso"] = "Sua pergunta foi enviada aos instrutores e colegas!";
        return RedirectToPage(new { id = id });
    }

    public async Task<IActionResult> OnPostResponderDuvidaAsync(int id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return RedirectToPage("/Conta/Login");

        AlunoNomeCompleto = user.NomeCompleto ?? user.UserName ?? "Aluno";
        var nivelAtual = AvaAcademico.Services.GamificacaoService.CalcularNivel(user.PontosXp);
        AlunoPatente = $"Nível {nivelAtual.Nivel} • {nivelAtual.Titulo}";

        if (string.IsNullOrWhiteSpace(NovaRespostaDuvida.Resposta) || NovaRespostaDuvida.DuvidaId <= 0)
        {
            TempData["MensagemErro"] = "Digite uma resposta antes de enviar.";
            return RedirectToPage(new { id = id });
        }

        bool isInstrutor = User.IsInRole("Administrador");

        var resposta = new RespostaDuvidaAula
        {
            DuvidaAulaId = NovaRespostaDuvida.DuvidaId,
            UsuarioId = user.Id,
            Resposta = NovaRespostaDuvida.Resposta.Trim(),
            IsInstrutorOuAdmin = isInstrutor,
            CriadoEm = DateTime.UtcNow
        };

        _context.RespostasDuvidasAulas.Add(resposta);
        await _context.SaveChangesAsync();

        TempData["MensagemSucesso"] = "Resposta publicada com sucesso!";
        return RedirectToPage(new { id = id });
    }

    // Stream seguro do vídeo (por ID da aula, validando matrícula e contenção em wwwroot/videos)
    public async Task<IActionResult> OnGetStreamAsync(int id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var aula = await _context.Aulas
            .Include(a => a.Modulo)
            .FirstOrDefaultAsync(a => a.Id == id);
        if (aula == null || aula.Modulo == null || string.IsNullOrWhiteSpace(aula.NomeArquivoVideo))
        {
            return NotFound();
        }

        if (!User.IsInRole("Administrador"))
        {
            var matriculado = await _context.Matriculas
                .AnyAsync(m => m.UsuarioId == user.Id && m.CursoId == aula.Modulo.CursoId && m.Status == "Ativa");
            if (!matriculado) return Forbid();
        }

        var nomeSeguro = Path.GetFileName(aula.NomeArquivoVideo);
        var ext = Path.GetExtension(nomeSeguro).ToLowerInvariant();
        var extensoesPermitidas = new[] { ".mp4", ".webm", ".ogg", ".mov" };
        if (string.IsNullOrWhiteSpace(nomeSeguro) || !extensoesPermitidas.Contains(ext))
        {
            return NotFound();
        }

        var baseVideosDir = Path.GetFullPath(Path.Combine(_env.WebRootPath, "videos"));
        var caminho = Path.GetFullPath(Path.Combine(baseVideosDir, nomeSeguro));
        if (!caminho.StartsWith(baseVideosDir + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            || !System.IO.File.Exists(caminho))
        {
            return NotFound();
        }

        var mimeType = ext switch
        {
            ".mp4"  => "video/mp4",
            ".webm" => "video/webm",
            ".ogg"  => "video/ogg",
            ".mov"  => "video/quicktime",
            _       => "application/octet-stream"
        };

        return new PhysicalFileResult(caminho, mimeType)
        {
            EnableRangeProcessing = true
        };
    }

    // Salva anotação pessoal via AJAX (sem recarregar a página)
    public async Task<IActionResult> OnPostSalvarAnotacaoAjaxAsync(int id, [FromBody] SalvarAnotacaoInput input)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return new StatusCodeResult(401);

        var texto = input?.Conteudo ?? string.Empty;
        if (texto.Length > 10000) texto = texto[..10000];

        var anotacao = await _context.AnotacoesAulas
            .FirstOrDefaultAsync(a => a.AulaId == id && a.UsuarioId == user.Id);

        if (anotacao == null)
        {
            anotacao = new AnotacaoAula
            {
                AulaId = id,
                UsuarioId = user.Id,
                Conteudo = texto,
                CriadoEm = DateTime.UtcNow,
                AtualizadoEm = DateTime.UtcNow
            };
            _context.AnotacoesAulas.Add(anotacao);
        }
        else
        {
            anotacao.Conteudo = texto;
            anotacao.AtualizadoEm = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync();

        return new JsonResult(new
        {
            success = true,
            atualizadoEm = anotacao.AtualizadoEm.ToLocalTime().ToString("HH:mm:ss")
        });
    }

    public class SalvarAnotacaoInput
    {
        public string? Conteudo { get; set; }
    }
}

