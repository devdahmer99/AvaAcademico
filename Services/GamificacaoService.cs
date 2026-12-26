using AvaAcademico.Data;
using AvaAcademico.Models;
using Microsoft.EntityFrameworkCore;

namespace AvaAcademico.Services;

public class GamificacaoService : IGamificacaoService
{
    private readonly AvaContext _context;
    private readonly ILogger<GamificacaoService> _logger;

    public GamificacaoService(AvaContext context, ILogger<GamificacaoService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<ResultadoGamificacao> ProcessarConclusaoAulaAsync(string usuarioId, int aulaId)
    {
        var resultado = new ResultadoGamificacao { Sucesso = true };

        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == usuarioId);
        if (user == null) return new ResultadoGamificacao { Sucesso = false };

        var aula = await _context.Aulas
            .Include(a => a.Modulo)
            .FirstOrDefaultAsync(a => a.Id == aulaId);

        if (aula == null || aula.Modulo == null) return new ResultadoGamificacao { Sucesso = false };

        int nivelAnterior = CalcularNivel(user.PontosXp).Nivel;

        // 1. Concede XP pela aula concluída (+15 XP)
        user.PontosXp += 15;
        resultado.XpGanho += 15;

        // 2. Verifica se todas as aulas do módulo foram concluídas pelo aluno
        var todasAulasModulo = await _context.Aulas
            .Where(a => a.ModuloId == aula.ModuloId)
            .Select(a => a.Id)
            .ToListAsync();

        var aulasConcluidasModulo = await _context.ProgressosAulas
            .Where(p => p.UsuarioId == usuarioId && todasAulasModulo.Contains(p.AulaId))
            .Select(p => p.AulaId)
            .Distinct()
            .ToListAsync();

        if (!aulasConcluidasModulo.Contains(aulaId))
        {
            aulasConcluidasModulo.Add(aulaId);
        }

        bool moduloCompleto = todasAulasModulo.Count > 0 && aulasConcluidasModulo.Count >= todasAulasModulo.Count;

        if (moduloCompleto)
        {
            string codigoBadge = $"MOD_{aula.Modulo.Id}_COMPLETED";
            var badge = await _context.Conquistas.FirstOrDefaultAsync(c => c.Codigo == codigoBadge);

            if (badge == null)
            {
                badge = CriarBadgeParaModulo(aula.Modulo);
                _context.Conquistas.Add(badge);
                await _context.SaveChangesAsync();
            }

            if (await ConcederSeNaoPossuirAsync(user, badge, resultado))
            {
                resultado.ModuloConcluido = true;
                resultado.NomeModuloConcluido = $"Módulo {aula.Modulo.Ordem:D2} — {aula.Modulo.Titulo}";
                resultado.ConquistaDesbloqueada = badge;
            }

            // Verifica marco de 10 módulos concluídos
            var modulosDesbloqueadosCount = await _context.ConquistasUsuarios
                .Include(cu => cu.Conquista)
                .CountAsync(cu => cu.UsuarioId == usuarioId && cu.Conquista.Categoria == "Modulo");

            if (modulosDesbloqueadosCount + (resultado.ModuloConcluido ? 1 : 0) >= 10)
            {
                var marco10 = await _context.Conquistas.FirstOrDefaultAsync(c => c.Codigo == "MODULOS_10_CONCLUIDOS");
                if (marco10 != null)
                {
                    await ConcederSeNaoPossuirAsync(user, marco10, resultado);
                }
            }
        }

        // 3. Verifica se todas as aulas do curso foram concluídas pelo aluno
        var todasAulasCurso = await _context.Aulas
            .Where(a => a.Modulo != null && a.Modulo.CursoId == aula.Modulo.CursoId)
            .Select(a => a.Id)
            .ToListAsync();

        var aulasConcluidasCurso = await _context.ProgressosAulas
            .Where(p => p.UsuarioId == usuarioId && todasAulasCurso.Contains(p.AulaId))
            .Select(p => p.AulaId)
            .Distinct()
            .ToListAsync();

        if (!aulasConcluidasCurso.Contains(aulaId))
        {
            aulasConcluidasCurso.Add(aulaId);
        }

        bool cursoCompleto = todasAulasCurso.Count > 0 && aulasConcluidasCurso.Count >= todasAulasCurso.Count;
        if (cursoCompleto)
        {
            string codigoCurso = $"CURSO_{aula.Modulo.CursoId}_COMPLETED";
            var badgeCurso = await _context.Conquistas.FirstOrDefaultAsync(c => c.Codigo == codigoCurso);
            if (badgeCurso != null && await ConcederSeNaoPossuirAsync(user, badgeCurso, resultado))
            {
                resultado.ConquistaDesbloqueada = badgeCurso;
                resultado.ModuloConcluido = true;
                resultado.NomeModuloConcluido = "Formação Completa — 100% Concluída!";
            }
        }

        await _context.SaveChangesAsync();

        var infoNivel = CalcularNivel(user.PontosXp);
        resultado.XpTotal = user.PontosXp;
        resultado.Nivel = infoNivel.Nivel;
        resultado.TituloNivel = infoNivel.Titulo;
        resultado.SubiuDeNivel = infoNivel.Nivel > nivelAnterior;

        return resultado;
    }

    public async Task<ResultadoGamificacao> ProcessarConclusaoLaboratorioAsync(string usuarioId, int laboratorioId)
    {
        var resultado = new ResultadoGamificacao { Sucesso = true };

        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == usuarioId);
        if (user == null) return new ResultadoGamificacao { Sucesso = false };

        var lab = await _context.Laboratorios
            .Include(l => l.Modulo)
            .FirstOrDefaultAsync(l => l.Id == laboratorioId);
        if (lab == null) return new ResultadoGamificacao { Sucesso = false };

        int nivelAnterior = CalcularNivel(user.PontosXp).Nivel;

        // 1. Credita XP base do laboratório
        user.PontosXp += lab.Pontos;
        resultado.XpGanho += lab.Pontos;

        // 2. Busca ou cria emblema dedicado deste laboratório
        string codigoLab = $"LAB_{lab.Id}_COMPLETED";
        var badgeLab = await _context.Conquistas.FirstOrDefaultAsync(c => c.Codigo == codigoLab);
        if (badgeLab == null)
        {
            badgeLab = CriarBadgeParaLaboratorio(lab);
            _context.Conquistas.Add(badgeLab);
            await _context.SaveChangesAsync();
        }

        if (await ConcederSeNaoPossuirAsync(user, badgeLab, resultado))
        {
            resultado.ConquistaDesbloqueada = badgeLab;
        }

        // 3. Conta total de laboratórios distintos concluídos pelo aluno
        var labsResolvidosCount = await _context.InstanciasLaboratorios
            .Where(i => i.UsuarioId == usuarioId && i.Resolvido)
            .Select(i => i.LaboratorioId)
            .Distinct()
            .CountAsync();

        var totalLabsAtivos = await _context.Laboratorios.CountAsync(l => l.Ativo);

        // Verifica marcos de laboratórios
        var marcosElegiveis = new List<string>();
        if (labsResolvidosCount >= 1) marcosElegiveis.Add("PRIMEIRO_LAB_CONCLUIDO");
        if (labsResolvidosCount >= 5) marcosElegiveis.Add("LABS_5_CONCLUIDOS");
        if (labsResolvidosCount >= 15) marcosElegiveis.Add("LABS_15_CONCLUIDOS");
        if (totalLabsAtivos > 0 && labsResolvidosCount >= totalLabsAtivos) marcosElegiveis.Add("LABS_ALL_CONCLUIDOS");

        foreach (var codigoMarco in marcosElegiveis)
        {
            var marco = await _context.Conquistas.FirstOrDefaultAsync(c => c.Codigo == codigoMarco);
            if (marco != null)
            {
                await ConcederSeNaoPossuirAsync(user, marco, resultado);
            }
        }

        // Prioriza mostrar o emblema do laboratório ou marco lendário se acabou de completar todos
        if (resultado.ConquistasDesbloqueadas.Any(c => c.Codigo == "LABS_ALL_CONCLUIDOS"))
        {
            resultado.ConquistaDesbloqueada = resultado.ConquistasDesbloqueadas.First(c => c.Codigo == "LABS_ALL_CONCLUIDOS");
        }
        else if (resultado.ConquistaDesbloqueada == null && resultado.ConquistasDesbloqueadas.Any())
        {
            resultado.ConquistaDesbloqueada = resultado.ConquistasDesbloqueadas.First();
        }

        await _context.SaveChangesAsync();

        var infoNivel = CalcularNivel(user.PontosXp);
        resultado.XpTotal = user.PontosXp;
        resultado.Nivel = infoNivel.Nivel;
        resultado.TituloNivel = infoNivel.Titulo;
        resultado.SubiuDeNivel = infoNivel.Nivel > nivelAnterior;

        return resultado;
    }

    private async Task<bool> ConcederSeNaoPossuirAsync(ApplicationUser user, Conquista badge, ResultadoGamificacao resultado)
    {
        bool jaPossui = await _context.ConquistasUsuarios
            .AnyAsync(cu => cu.UsuarioId == user.Id && cu.ConquistaId == badge.Id);
        if (jaPossui) return false;

        _context.ConquistasUsuarios.Add(new ConquistaUsuario
        {
            UsuarioId = user.Id,
            ConquistaId = badge.Id,
            DesbloqueadoEm = DateTime.UtcNow
        });

        user.PontosXp += badge.XpRecompensa;
        resultado.XpGanho += badge.XpRecompensa;
        resultado.ConquistasDesbloqueadas.Add(badge);
        return true;
    }

    public async Task<ResultadoGamificacao> CreditarXpAsync(string usuarioId, int xp, string motivo)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == usuarioId);
        if (user == null) return new ResultadoGamificacao { Sucesso = false };

        int nivelAnterior = CalcularNivel(user.PontosXp).Nivel;
        user.PontosXp += xp;
        await _context.SaveChangesAsync();

        var infoNivel = CalcularNivel(user.PontosXp);

        return new ResultadoGamificacao
        {
            Sucesso = true,
            XpGanho = xp,
            XpTotal = user.PontosXp,
            Nivel = infoNivel.Nivel,
            TituloNivel = infoNivel.Titulo,
            SubiuDeNivel = infoNivel.Nivel > nivelAnterior
        };
    }

    public async Task<ResultadoGamificacao> DesbloquearConquistaAsync(string usuarioId, string codigoConquista)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == usuarioId);
        var conquista = await _context.Conquistas.FirstOrDefaultAsync(c => c.Codigo == codigoConquista);

        if (user == null || conquista == null) return new ResultadoGamificacao { Sucesso = false };

        var resultado = new ResultadoGamificacao { Sucesso = true };
        int nivelAnterior = CalcularNivel(user.PontosXp).Nivel;

        if (await ConcederSeNaoPossuirAsync(user, conquista, resultado))
        {
            resultado.ConquistaDesbloqueada = conquista;
            await _context.SaveChangesAsync();
        }

        var infoNivel = CalcularNivel(user.PontosXp);
        resultado.XpTotal = user.PontosXp;
        resultado.Nivel = infoNivel.Nivel;
        resultado.TituloNivel = infoNivel.Titulo;
        resultado.SubiuDeNivel = infoNivel.Nivel > nivelAnterior;

        return resultado;
    }

    public async Task<PerfilGamificacaoDto> ObterPerfilGamificacaoAsync(string usuarioId)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == usuarioId);
        int xpTotal = user?.PontosXp ?? 0;

        var infoNivel = CalcularNivel(xpTotal);

        var todasConquistas = await _context.Conquistas
            .Include(c => c.Modulo)
            .OrderBy(c => c.Categoria == "Curso" ? 0 : c.Categoria == "Marco" ? 1 : c.Categoria == "Modulo" ? 2 : 3)
            .ThenBy(c => c.Modulo != null ? c.Modulo.Ordem : 999)
            .ThenBy(c => c.Id)
            .ToListAsync();

        var minhasConquistas = await _context.ConquistasUsuarios
            .Where(cu => cu.UsuarioId == usuarioId)
            .ToDictionaryAsync(cu => cu.ConquistaId, cu => cu.DesbloqueadoEm);

        var listaDetalhada = todasConquistas.Select(c => new ConquistaDetalhadaDto
        {
            Id = c.Id,
            Codigo = c.Codigo,
            Titulo = c.Titulo,
            Descricao = c.Descricao,
            Icone = c.Icone,
            CorDestaque = c.CorDestaque,
            Categoria = c.Categoria,
            Raridade = DeterminarRaridade(c),
            XpRecompensa = c.XpRecompensa,
            ModuloId = c.ModuloId,
            Desbloqueada = minhasConquistas.ContainsKey(c.Id),
            DesbloqueadoEm = minhasConquistas.TryGetValue(c.Id, out var data) ? data : null
        }).ToList();

        int deltaNivel = Math.Max(1, infoNivel.XpProximo - infoNivel.XpMinimo);
        int progressoNivel = Math.Clamp(xpTotal - infoNivel.XpMinimo, 0, deltaNivel);
        int percentual = (int)Math.Round((double)progressoNivel / deltaNivel * 100);

        return new PerfilGamificacaoDto
        {
            PontosXp = xpTotal,
            Nivel = infoNivel.Nivel,
            TituloNivel = infoNivel.Titulo,
            XpMinimoNivelAtual = infoNivel.XpMinimo,
            XpProximoNivel = infoNivel.XpProximo,
            PercentualProgressoNivel = percentual,
            TotalConquistasDesbloqueadas = minhasConquistas.Count,
            TotalConquistasDisponiveis = todasConquistas.Count,
            ModulosConquistados = listaDetalhada.Count(c => c.Categoria == "Modulo" && c.Desbloqueada),
            ModulosTotais = listaDetalhada.Count(c => c.Categoria == "Modulo"),
            LabsConquistados = listaDetalhada.Count(c => c.Categoria == "Laboratorio" && c.Desbloqueada),
            LabsTotais = listaDetalhada.Count(c => c.Categoria == "Laboratorio"),
            MarcosConquistados = listaDetalhada.Count(c => (c.Categoria == "Marco" || c.Categoria == "Curso") && c.Desbloqueada),
            MarcosTotais = listaDetalhada.Count(c => c.Categoria == "Marco" || c.Categoria == "Curso"),
            Conquistas = listaDetalhada
        };
    }

    public async Task GerarConquistasPadraoModulosAsync(int cursoId)
    {
        await SincronizarConquistasCursoAsync(cursoId);
    }

    public async Task SincronizarConquistasCursoAsync(int cursoId)
    {
        var curso = await _context.Cursos.FirstOrDefaultAsync(c => c.Id == cursoId);
        if (curso == null) return;

        var modulos = await _context.Modulos
            .Where(m => m.CursoId == cursoId)
            .OrderBy(m => m.Ordem)
            .ToListAsync();

        var modulosIds = modulos.Select(m => m.Id).ToList();

        var conquistasExistentes = await _context.Conquistas
            .ToDictionaryAsync(c => c.Codigo, c => c);

        // 1. Badges únicos e bem identificados para cada módulo
        foreach (var mod in modulos)
        {
            var modelo = CriarBadgeParaModulo(mod);
            if (!conquistasExistentes.TryGetValue(modelo.Codigo, out var existente))
            {
                _context.Conquistas.Add(modelo);
                conquistasExistentes[modelo.Codigo] = modelo;
            }
            else
            {
                existente.Titulo = modelo.Titulo;
                existente.Descricao = modelo.Descricao;
                existente.Icone = modelo.Icone;
                existente.CorDestaque = modelo.CorDestaque;
                existente.Categoria = "Modulo";
                existente.ModuloId = mod.Id;
                existente.CursoId = cursoId;
            }
        }

        // 2. Badges individuais para cada laboratório VPN ativo
        var labs = await _context.Laboratorios
            .Include(l => l.Modulo)
            .Where(l => l.Ativo && l.ModuloId != null && modulosIds.Contains(l.ModuloId.Value))
            .OrderBy(l => l.Modulo!.Ordem)
            .ThenBy(l => l.Id)
            .ToListAsync();

        foreach (var lab in labs)
        {
            var modeloLab = CriarBadgeParaLaboratorio(lab);
            if (!conquistasExistentes.TryGetValue(modeloLab.Codigo, out var existente))
            {
                _context.Conquistas.Add(modeloLab);
                conquistasExistentes[modeloLab.Codigo] = modeloLab;
            }
            else
            {
                existente.Titulo = modeloLab.Titulo;
                existente.Descricao = modeloLab.Descricao;
                existente.Icone = modeloLab.Icone;
                existente.CorDestaque = modeloLab.CorDestaque;
                existente.Categoria = "Laboratorio";
                existente.ModuloId = lab.ModuloId;
                existente.CursoId = cursoId;
            }
        }

        // 3. Marcos de Laboratórios & Formação
        var marcos = new List<Conquista>
        {
            new()
            {
                Codigo = "PRIMEIRO_LAB_CONCLUIDO",
                Titulo = "Primeiro Lab VPN Concluído",
                Descricao = "Validou a primeira flag em um ambiente prático isolado via WireGuard.",
                Icone = "bi-flag-fill",
                CorDestaque = "#ef4444",
                Categoria = "Marco",
                XpRecompensa = 150,
                CursoId = cursoId,
                CriadoEm = DateTime.UtcNow
            },
            new()
            {
                Codigo = "LABS_5_CONCLUIDOS",
                Titulo = "Praticante Hands-on (5 Labs)",
                Descricao = "Concluiu 5 laboratórios práticos distintos com validação de flag.",
                Icone = "bi-cpu-fill",
                CorDestaque = "#f97316",
                Categoria = "Marco",
                XpRecompensa = 250,
                CursoId = cursoId,
                CriadoEm = DateTime.UtcNow
            },
            new()
            {
                Codigo = "LABS_15_CONCLUIDOS",
                Titulo = "Especialista Prático (15 Labs)",
                Descricao = "Completou 15 laboratórios práticos em diferentes módulos da trilha.",
                Icone = "bi-lightning-charge-fill",
                CorDestaque = "#a855f7",
                Categoria = "Marco",
                XpRecompensa = 500,
                CursoId = cursoId,
                CriadoEm = DateTime.UtcNow
            },
            new()
            {
                Codigo = "LABS_ALL_CONCLUIDOS",
                Titulo = "Mestre dos Laboratórios VPN",
                Descricao = $"Completou 100% dos {labs.Count} laboratórios práticos da formação.",
                Icone = "bi-gem",
                CorDestaque = "#eab308",
                Categoria = "Marco",
                XpRecompensa = 1000,
                CursoId = cursoId,
                CriadoEm = DateTime.UtcNow
            },
            new()
            {
                Codigo = "MODULOS_10_CONCLUIDOS",
                Titulo = "Maratonista de Estudos (10 Módulos)",
                Descricao = "Concluiu 100% das aulas em 10 módulos completos da formação.",
                Icone = "bi-fire",
                CorDestaque = "#ec4899",
                Categoria = "Marco",
                XpRecompensa = 300,
                CursoId = cursoId,
                CriadoEm = DateTime.UtcNow
            },
            new()
            {
                Codigo = $"CURSO_{cursoId}_COMPLETED",
                Titulo = $"Formação Completa: {curso.Titulo}",
                Descricao = "Completou 100% dos módulos e aulas desta formação oficial na EJ Academy.",
                Icone = "bi-trophy-fill",
                CorDestaque = "#f59e0b",
                Categoria = "Curso",
                XpRecompensa = 1000,
                CursoId = cursoId,
                CriadoEm = DateTime.UtcNow
            }
        };

        foreach (var m in marcos)
        {
            if (!conquistasExistentes.TryGetValue(m.Codigo, out var existente))
            {
                _context.Conquistas.Add(m);
            }
            else
            {
                existente.Titulo = m.Titulo;
                existente.Descricao = m.Descricao;
                existente.Icone = m.Icone;
                existente.CorDestaque = m.CorDestaque;
                existente.Categoria = m.Categoria;
                existente.XpRecompensa = m.XpRecompensa;
                existente.CursoId = cursoId;
            }
        }

        await _context.SaveChangesAsync();
    }

    private static string DeterminarRaridade(Conquista c)
    {
        if (c.Categoria == "Curso" || c.Codigo == "LABS_ALL_CONCLUIDOS") return "Lendário";
        if (c.Categoria == "Marco" || c.XpRecompensa >= 250) return "Épico";
        if (c.Categoria == "Laboratorio") return "Raro";
        return "Módulo";
    }

    private static (string Icone, string Cor) ObterEstiloPorTema(string texto, int ordem)
    {
        string tit = texto.ToLowerInvariant();
        if (tit.Contains("linux") || tit.Contains("shell") || tit.Contains("bash")) return ("bi-terminal-fill", "#10b981");
        if (tit.Contains("python")) return ("bi-filetype-py", "#3b82f6");
        if (tit.Contains("linguagem c") || tit.Contains("programação c") || tit.EndsWith(" c")) return ("bi-code-slash", "#0284c7");
        if (tit.Contains("powershell")) return ("bi-terminal-plus", "#2563eb");
        if (tit.Contains("rede") || tit.Contains("tcp") || tit.Contains("protocolo") || tit.Contains("wireshark")) return ("bi-diagram-3-fill", "#06b6d4");
        if (tit.Contains("information") || tit.Contains("recon") || tit.Contains("osint") || tit.Contains("gathering") || tit.Contains("enumera")) return ("bi-search", "#8b5cf6");
        if (tit.Contains("scan") || tit.Contains("nmap") || tit.Contains("porta")) return ("bi-radar", "#f59e0b");
        if (tit.Contains("web") || tit.Contains("http") || tit.Contains("owasp") || tit.Contains("burp")) return ("bi-globe2", "#6366f1");
        if (tit.Contains("sql") || tit.Contains("banco") || tit.Contains("database")) return ("bi-database-lock", "#0ea5e9");
        if (tit.Contains("xss") || tit.Contains("csrf") || tit.Contains("client")) return ("bi-window-stack", "#7c3aed");
        if (tit.Contains("hash") || tit.Contains("senha") || tit.Contains("cripto") || tit.Contains("brute")) return ("bi-key-fill", "#ec4899");
        if (tit.Contains("metasploit") || tit.Contains("exploit") || tit.Contains("vulnerab")) return ("bi-lightning-charge-fill", "#ef4444");
        if (tit.Contains("buffer") || tit.Contains("assembly") || tit.Contains("binár") || tit.Contains("reverse")) return ("bi-cpu-fill", "#dc2626");
        if (tit.Contains("windows") || tit.Contains("active directory") || tit.Contains("ad ")) return ("bi-windows", "#2563eb");
        if (tit.Contains("pós") || tit.Contains("pos-") || tit.Contains("privesc") || tit.Contains("pivot") || tit.Contains("tunel")) return ("bi-shield-shaded", "#d97706");
        if (tit.Contains("wi-fi") || tit.Contains("wifi") || tit.Contains("wireless")) return ("bi-wifi", "#14b8a6");
        if (tit.Contains("mobile") || tit.Contains("android")) return ("bi-phone-fill", "#16a34a");
        if (tit.Contains("relatório") || tit.Contains("relatorio") || tit.Contains("report") || tit.Contains("document")) return ("bi-file-earmark-check-fill", "#4f46e5");

        string[] cores = { "#2563eb", "#0d9488", "#7c3aed", "#d97706", "#e11d48", "#0284c7", "#16a34a", "#9333ea" };
        string[] icones = { "bi-award-fill", "bi-shield-check", "bi-layers-fill", "bi-patch-check-fill", "bi-compass-fill", "bi-hdd-network-fill" };
        return (icones[Math.Abs(ordem) % icones.Length], cores[Math.Abs(ordem) % cores.Length]);
    }

    private static string LimparTituloModulo(string? titulo)
    {
        var t = (titulo ?? string.Empty).Trim();
        // Remove prefixos numéricos duplicados tipo "07 - " ou "Módulo 07 -"
        t = System.Text.RegularExpressions.Regex.Replace(t, @"^(M[oó]dulo\s*)?\d+\s*[-–:.]\s*", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return string.IsNullOrWhiteSpace(t) ? (titulo ?? string.Empty) : t;
    }

    private static readonly Dictionary<int, (string ModTitulo, string ModDesc, string ModIcone, string ModCor, string LabTitulo, string LabDesc, string LabIcone, string LabCor)> CatalogoCompetencias = new()
    {
        [7]  = ("Mestre do Terminal Linux", "Dominou navegação avançada, gerenciamento de processos, permissões e administração de sistemas Linux via CLI.", "bi-terminal-fill", "#10b981",
                "Operador Prático: Shell & Permissões Linux", "Validou em laboratório VPN o domínio de comandos Linux, análise de permissões e hardening do ambiente.", "bi-terminal-split", "#059669"),
        [8]  = ("Especialista em CLI Windows", "Dominou o prompt de comando Windows, automação administrativa, variáveis de ambiente e diagnóstico local.", "bi-windows", "#0284c7",
                "Operador Prático: Automação de Prompt", "Concluiu o desafio prático em laboratório focado em automação de linha de comando e variáveis de sistema.", "bi-command", "#0369a1"),
        [9]  = ("Arquiteto de Protocolos Web & HTTP", "Compreendeu profundamente a arquitetura Web, métodos HTTP, cabeçalhos de segurança, cookies e sessões.", "bi-globe2", "#6366f1",
                "Analista Prático: Tráfego & Cabeçalhos HTTP", "Inspecionou requisições, respostas e cabeçalhos HTTP em cenário prático isolado via VPN.", "bi-hdd-network-fill", "#4f46e5"),
        [10] = ("Analista Forense de Logs", "Desenvolveu capacidade de correlacionar eventos, rastrear anomalias e extrair evidências de logs de servidores.", "bi-file-earmark-medical-fill", "#f59e0b",
                "Investigador Prático: Threat Hunting em Logs", "Conduziu investigação forense em logs reais de acesso e reconstruiu a linha do tempo do incidente.", "bi-binoculars-fill", "#d97706"),
        [11] = ("Especialista em Redes & TCP/IP", "Dominou a pilha TCP/IP, roteamento, sub-redes, portas, handshakes e comunicação em redes corporativas.", "bi-diagram-3-fill", "#06b6d4",
                "Engenheiro Prático: Diagnóstico TCP/IP", "Diagnosticou conectividade, rotas e serviços de rede em ambiente prático dedicado via VPN.", "bi-router-fill", "#0891b2"),
        [12] = ("Analista de Tráfego & Pacotes", "Dominou a captura, filtragem e inspeção detalhada de pacotes e protocolos em redes com analisadores.", "bi-activity", "#0ea5e9",
                "Inspetor Prático: Captura de Protocolos", "Analisou capturas de tráfego e identificou padrões de comunicação em laboratório prático.", "bi-soundwave", "#0284c7"),
        [13] = ("Engenheiro de Automação Bash", "Construiu scripts reutilizáveis em Bash para automação de rotinas, parsing de dados e operações em Linux.", "bi-code-square", "#14b8a6",
                "Desenvolvedor Prático: Scripts Bash", "Criou e executou automações em Bash Scripting para resolver desafios técnicos em ambiente Linux.", "bi-file-code-fill", "#0d9488"),
        [14] = ("Especialista em PowerShell", "Dominou cmdlets, pipelines de objetos e automação avançada de administração e auditoria com PowerShell.", "bi-terminal-plus", "#2563eb",
                "Automatizador Prático: PowerShell & Parsing", "Resolveu o laboratório prático utilizando automação administrativa e parsing estruturado.", "bi-braces-asterisk", "#1d4ed8"),
        [15] = ("Programador de Sistemas em C", "Aprofundou conhecimentos em linguagem C, ponteiros, alocação de memória, sockets e baixo nível.", "bi-code-slash", "#3b82f6",
                "Analista Prático: Memória & Linguagem C", "Aplicou fundamentos de linguagem C e gerenciamento seguro de memória em ambiente prático.", "bi-memory", "#2563eb"),
        [16] = ("Desenvolvedor Python para Segurança", "Dominou o desenvolvimento de scripts, automações e ferramentas sob medida em Python aplicadas à segurança.", "bi-filetype-py", "#eab308",
                "Construtor Prático: Ferramentas em Python", "Desenvolveu automações em Python para segurança defensiva e análise técnica em laboratório VPN.", "bi-gear-wide-connected", "#ca8a04"),
        [17] = ("Mestre em Utilitários de Rede", "Dominou ferramentas essenciais de conectividade, transferência de dados, túneis e testes de sockets.", "bi-tools", "#64748b",
                "Operador Prático: Diagnóstico de Sockets", "Aplicou utilitários de rede e diagnóstico de portas para validação de serviços em laboratório.", "bi-plug-fill", "#475569"),
        [18] = ("Analista de OSINT Corporativo", "Dominou técnicas de inteligência em fontes abertas para mapear exposição pública e superfície organizacional.", "bi-building-check", "#8b5cf6",
                "Auditor Prático: Exposição Pública (OSINT)", "Executou revisão de exposição pública corporativa em ambiente controlado e validou os achados.", "bi-eye-fill", "#7c3aed"),
        [19] = ("Mapeador de Infraestrutura & DNS", "Dominou o levantamento de ativos, registros DNS, blocos IP e arquitetura externa de infraestrutura.", "bi-hdd-rack-fill", "#7c3aed",
                "Auditor Prático: Inventário de Infra & DNS", "Realizou inventário técnico de infraestrutura e análise de registros DNS em laboratório isolado.", "bi-diagram-2-fill", "#6d28d9"),
        [20] = ("Especialista em Reconhecimento Web", "Dominou técnicas de descoberta de rotas, tecnologias, subdomínios e superfície de aplicações Web.", "bi-search", "#6366f1",
                "Auditor Prático: Superfície Web & Diretórios", "Mapeou endpoints, diretórios e estrutura de aplicação Web em desafio prático via VPN.", "bi-window-sidebar", "#4f46e5"),
        [21] = ("Especialista em Mapeamento de Redes", "Dominou técnicas de varredura, identificação de serviços, versões e avaliação de exposição de portas.", "bi-radar", "#f59e0b",
                "Auditor Prático: Serviços & Hardening de Portas", "Auditou serviços expostos e validou controles de hardening de portas em laboratório prático.", "bi-broadcast", "#d97706"),
        [22] = ("Especialista em Defesas de Borda & WAF", "Compreendeu o funcionamento de firewalls, WAFs, IDS/IPS, rate limiting e arquitetura de defesa em profundidade.", "bi-shield-shaded", "#ef4444",
                "Engenheiro Prático: WAF & Rate Limiting", "Avaliou comportamentos de WAF, rate limiting e defesas de borda em cenário prático controlado.", "bi-bricks", "#dc2626"),
        [23] = ("Engenheiro de Pacotes com Scapy", "Dominou a criação, manipulação e inspeção programática de pacotes de rede camada a camada com Scapy.", "bi-cpu", "#06b6d4",
                "Construtor Prático: Inspeção de Pacotes", "Construiu e inspecionou pacotes customizados em Python/Scapy dentro do ambiente prático.", "bi-bezier2", "#0891b2"),
        [24] = ("Especialista em Enumeração de Serviços", "Dominou metodologias estruturadas para inventariar serviços, banners, protocolos e configurações de rede.", "bi-list-columns-reverse", "#a855f7",
                "Auditor Prático: Enumeração Defensiva", "Conduziu revisão minuciosa de serviços e enumeração defensiva em laboratório dedicado.", "bi-clipboard2-pulse-fill", "#9333ea"),
        [25] = ("Analista de Vulnerabilidades (CVE/CVSS)", "Dominou identificação, classificação de severidade (CVSS), correlação de CVEs e priorização de correções.", "bi-bug-fill", "#f97316",
                "Triador Prático: Gestão de Riscos & CVEs", "Executou análise e triagem técnica de vulnerabilidades com priorização baseada em impacto.", "bi-shield-exclamation", "#ea580c"),
        [26] = ("Operador de Validação de Segurança", "Dominou frameworks de verificação de vulnerabilidades, validação de controles e gestão de módulos de teste.", "bi-lightning-charge-fill", "#ef4444",
                "Auditor Prático: Validação de Patches", "Validou correções de segurança e gestão de módulos de verificação em ambiente isolado.", "bi-patch-check-fill", "#dc2626"),
        [27] = ("Especialista em Credenciais & Hashes Linux", "Dominou mecanismos de autenticação Linux, algoritmos de hash modernos (PAM/Yescrypt) e proteção de senhas.", "bi-key-fill", "#ec4899",
                "Protetor Prático: PAM & Hashes Linux", "Auditou políticas de senhas, armazenamento seguro e proteção de hashes em sistemas Linux.", "bi-file-lock2-fill", "#db2777"),
        [28] = ("Especialista em Autenticação Windows", "Dominou arquitetura de credenciais Windows, mecanismos de autenticação e boas práticas de proteção.", "bi-shield-lock-fill", "#e11d48",
                "Protetor Prático: Credenciais Windows", "Validou políticas de autenticação e controles de proteção de credenciais em laboratório prático.", "bi-person-lock", "#be123c"),
        [29] = ("Arquiteto de Segurança em Active Directory", "Compreendeu estruturas de domínio corporativo, escalonamento de privilégios e defesa de Active Directory.", "bi-diagram-3", "#dc2626",
                "Guardião Prático: Privilégio Mínimo & AD", "Aplicou princípios de hardening em redes corporativas e segregação de privilégio mínimo.", "bi-building-lock", "#b91c1c"),
        [30] = ("Especialista em Proteção de Identidade", "Dominou avaliação de força de credenciais, gestão de políticas de acesso e mitigação de tentativas automatizadas.", "bi-fingerprint", "#f43f5e",
                "Defensor Prático: Lockout & Rate Limiting", "Validou mecanismos de bloqueio de conta e proteção contra força bruta em laboratório VPN.", "bi-lock-fill", "#e11d48"),
        [31] = ("Analista de Baixo Nível x86/x64 (Windows)", "Dominou registradores, pilha de execução, instruções Assembly e arquitetura interna de processos Windows.", "bi-cpu-fill", "#7c3aed",
                "Engenheiro Prático: Arquitetura & Memória x64", "Analisou comportamento de memória e mitigações em arquitetura x86/x64 em desafio prático.", "bi-motherboard-fill", "#6d28d9"),
        [32] = ("Analista de Baixo Nível x64 (Linux)", "Dominou arquitetura ELF, chamadas de sistema, Assembly Linux x64 e mecanismos de compilação segura.", "bi-motherboard", "#6366f1",
                "Engenheiro Prático: Compilação Segura Linux", "Validou flags de compilação segura e proteção de binários ELF em laboratório prático Linux.", "bi-sliders2", "#4f46e5"),
        [33] = ("Especialista em Segurança de Memória (Windows)", "Compreendeu a anatomia de falhas de corrupção de memória e técnicas de prevenção em código nativo Windows.", "bi-layers-fill", "#b91c1c",
                "Protetor Prático: Prevenção de Corrupção de Memória", "Diagnosticou e mitigou falhas de gerenciamento de memória em código nativo no laboratório.", "bi-shield-plus", "#991b1b"),
        [34] = ("Pesquisador de Segurança de Binários", "Aprofundou análise de fluxos de execução, revisão de código seguro e avaliação de binários em sistemas Windows.", "bi-eyeglasses", "#9333ea",
                "Auditor Prático: Código Seguro & SAST", "Executou revisão de código seguro e análise estática (SAST) para eliminar falhas críticas.", "bi-code-square", "#7e22ce"),
        [35] = ("Especialista em Mitigações DEP & ASLR", "Dominou mecanismos modernos de proteção de memória do sistema operacional como DEP/NX e randomização ASLR.", "bi-shield-fill-check", "#0d9488",
                "Verificador Prático: Proteções DEP/NX & ASLR", "Auditou e comprovou a eficácia de mitigações DEP/NX e ASLR em binários no ambiente prático.", "bi-check2-all", "#0f766e"),
        [36] = ("Especialista em Segurança de Memória (Linux)", "Dominou proteção de pilha, stack canaries, PIE, RELRO e prevenção de falhas de memória em sistemas Linux.", "bi-hdd-fill", "#059669",
                "Engenheiro Prático: Hardening & Sanitizers Linux", "Aplicou hardening de binários e sanitizers de memória para blindar aplicações em Linux.", "bi-wrench-adjustable-circle-fill", "#047857"),
        [37] = ("Analista de Advisories & Remediação", "Dominou interpretação de boletins de segurança (advisories), análise de impacto e planos de remediação.", "bi-journal-medical", "#d97706",
                "Engenheiro Prático: Correção de Dependências", "Analisou advisories técnicos e aplicou correções seguras em dependências vulneráveis.", "bi-bandaid-fill", "#b45309"),
        [38] = ("Especialista em AppSec & OWASP Top 10", "Dominou os principais riscos de segurança em aplicações Web (OWASP Top 10) e arquitetura de código seguro.", "bi-globe-americas", "#4f46e5",
                "Defensor Prático: Segurança Web (OWASP)", "Identificou e validou remediações para vulnerabilidades Web OWASP Top 10 em laboratório VPN.", "bi-shield-check", "#4338ca"),
        [39] = ("Analista de Detecção & Resposta a Incidentes", "Compreendeu vetores de movimentação lateral, persistência e técnicas de detecção e contenção de incidentes.", "bi-fire", "#ea580c",
                "Caçador Prático: Detecção de Persistência", "Detectou mecanismos de persistência e aplicou resposta a incidentes em cenário prático.", "bi-radar", "#c2410c"),
        [40] = ("Especialista em Defesa Contra Engenharia Social", "Dominou controles técnicos e organizacionais contra phishing, spoofing e ataques baseados em engenharia social.", "bi-people-fill", "#0891b2",
                "Guardião Prático: Controles Anti-Phishing", "Auditou registros SPF, DKIM, DMARC e controles anti-phishing em laboratório prático.", "bi-envelope-check-fill", "#0e7490"),
        [41] = ("Especialista em Segurança Wireless (WPA2/WPA3)", "Dominou arquitetura de redes sem fio, protocolos de criptografia WPA2/WPA3 e segmentação segura de Wi-Fi.", "bi-wifi", "#16a34a",
                "Arquiteto Prático: Redes Sem Fio & Segmentação", "Avaliou segurança de redes Wi-Fi, criptografia WPA3 e segmentação de acesso no laboratório.", "bi-router", "#15803d")
    };

    private static Conquista CriarBadgeParaModulo(Modulo modulo)
    {
        if (CatalogoCompetencias.TryGetValue(modulo.Ordem, out var info))
        {
            return new Conquista
            {
                Codigo = $"MOD_{modulo.Id}_COMPLETED",
                Titulo = info.ModTitulo,
                Descricao = info.ModDesc,
                Icone = info.ModIcone,
                CorDestaque = info.ModCor,
                Categoria = "Modulo",
                XpRecompensa = 100,
                ModuloId = modulo.Id,
                CursoId = modulo.CursoId,
                CriadoEm = DateTime.UtcNow
            };
        }

        var limpo = LimparTituloModulo(modulo.Titulo);
        var (icone, cor) = ObterEstiloPorTema(limpo, modulo.Ordem);
        var tituloBadge = $"Especialista em {limpo}";
        if (tituloBadge.Length > 145) tituloBadge = tituloBadge[..145];

        return new Conquista
        {
            Codigo = $"MOD_{modulo.Id}_COMPLETED",
            Titulo = tituloBadge,
            Descricao = $"Dominou os conceitos e práticas essenciais de {limpo}.",
            Icone = icone,
            CorDestaque = cor,
            Categoria = "Modulo",
            XpRecompensa = 100,
            ModuloId = modulo.Id,
            CursoId = modulo.CursoId,
            CriadoEm = DateTime.UtcNow
        };
    }

    private static Conquista CriarBadgeParaLaboratorio(Laboratorio lab)
    {
        var ordem = lab.Modulo?.Ordem ?? 0;
        if (CatalogoCompetencias.TryGetValue(ordem, out var info))
        {
            return new Conquista
            {
                Codigo = $"LAB_{lab.Id}_COMPLETED",
                Titulo = info.LabTitulo,
                Descricao = info.LabDesc,
                Icone = info.LabIcone,
                CorDestaque = info.LabCor,
                Categoria = "Laboratorio",
                XpRecompensa = 75,
                ModuloId = lab.ModuloId,
                CursoId = lab.Modulo?.CursoId,
                CriadoEm = DateTime.UtcNow
            };
        }

        var nomeBase = lab.Modulo != null ? LimparTituloModulo(lab.Modulo.Titulo) : lab.Titulo;
        var (_, cor) = ObterEstiloPorTema(nomeBase + " " + lab.Titulo, ordem);
        bool isShell = lab.PortaPadraoContainer == 22 || (lab.ImagemDocker?.Contains("shell", StringComparison.OrdinalIgnoreCase) ?? false);
        string icone = isShell ? "bi-terminal-split" : "bi-hdd-rack-fill";

        var tituloBadge = $"Operador Prático: {nomeBase}";
        if (tituloBadge.Length > 145) tituloBadge = tituloBadge[..145];

        return new Conquista
        {
            Codigo = $"LAB_{lab.Id}_COMPLETED",
            Titulo = tituloBadge,
            Descricao = $"Concluiu o desafio prático e validou a flag oficial do laboratório de {nomeBase}.",
            Icone = icone,
            CorDestaque = cor,
            Categoria = "Laboratorio",
            XpRecompensa = 75,
            ModuloId = lab.ModuloId,
            CursoId = lab.Modulo?.CursoId,
            CriadoEm = DateTime.UtcNow
        };
    }

    public static (int Nivel, string Titulo, int XpMinimo, int XpProximo) CalcularNivel(int xp)
    {
        if (xp < 300)   return (1, "Script Ingressante", 0, 300);
        if (xp < 800)   return (2, "Iniciante em Cibersegurança", 300, 800);
        if (xp < 1500)  return (3, "Operador de Reconhecimento", 800, 1500);
        if (xp < 2500)  return (4, "Especialista em Scanning & Enumeração", 1500, 2500);
        if (xp < 4000)  return (5, "Pentester Júnior", 2500, 4000);
        if (xp < 6000)  return (6, "Exploit Developer", 4000, 6000);
        if (xp < 8500)  return (7, "Web Hacker Avançado", 6000, 8500);
        if (xp < 11500) return (8, "Red Team Operator", 8500, 11500);
        if (xp < 15000) return (9, "Active Directory Infiltrator", 11500, 15000);

        return (10, "Master Cyber Guardian", 15000, 20000);
    }
}
