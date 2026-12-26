using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using AvaAcademico.Data;
using AvaAcademico.Models;
using Microsoft.EntityFrameworkCore;

namespace AvaAcademico.Services;

public class DockerService : IDockerService
{
    private static readonly Regex ContainerIdRegex = new("^[a-zA-Z0-9][a-zA-Z0-9_.-]{1,63}$", RegexOptions.Compiled);
    private static readonly HttpClient SharedHttp = new() { Timeout = TimeSpan.FromSeconds(75) };

    private readonly IServiceProvider _serviceProvider;
    private readonly IConfiguration _config;
    private readonly ILogger<DockerService> _logger;

    public DockerService(IServiceProvider serviceProvider, IConfiguration config, ILogger<DockerService> logger)
    {
        _serviceProvider = serviceProvider;
        _config = config;
        _logger = logger;
    }

    private string? RunnerUrl => _config["LabRunner:Url"]?.TrimEnd('/');
    private string? RunnerToken => _config["LabRunner:Token"];

    private HttpRequestMessage CreateRequest(HttpMethod method, string path, object? body = null)
    {
        var req = new HttpRequestMessage(method, $"{RunnerUrl}{path}");
        if (!string.IsNullOrEmpty(RunnerToken))
        {
            req.Headers.Add("X-Lab-Runner-Token", RunnerToken);
        }
        if (body != null)
        {
            req.Content = new StringContent(JsonSerializer.Serialize(body), System.Text.Encoding.UTF8, "application/json");
        }
        return req;
    }

    public async Task<bool> IsDockerDisponivelAsync()
    {
        if (string.IsNullOrWhiteSpace(RunnerUrl) || string.IsNullOrWhiteSpace(RunnerToken))
            return false;

        try
        {
            using var req = CreateRequest(HttpMethod.Get, "/health");
            using var res = await SharedHttp.SendAsync(req);
            if (!res.IsSuccessStatusCode) return false;
            var doc = await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync());
            return doc.RootElement.TryGetProperty("ok", out var okProp) && okProp.GetBoolean();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "LabRunner indisponível em {Url}", RunnerUrl);
            return false;
        }
    }

    public async Task<ResultadoDocker> IniciarLaboratorioAsync(Laboratorio lab, string usuarioId)
    {
        if (!await IsDockerDisponivelAsync())
        {
            return new ResultadoDocker
            {
                Sucesso = false,
                Mensagem = "Serviço de laboratórios VPN indisponível no momento."
            };
        }

        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AvaContext>();

        var instanciaExistente = await context.InstanciasLaboratorios
            .FirstOrDefaultAsync(i => i.LaboratorioId == lab.Id && i.UsuarioId == usuarioId && i.Status == "Executando" && i.ExpiraEm > DateTime.UtcNow);

        if (instanciaExistente != null)
        {
            if (await IsContainerExecutandoAsync(instanciaExistente.ContainerId))
            {
                return new ResultadoDocker
                {
                    Sucesso = true,
                    ContainerId = instanciaExistente.ContainerId,
                    PortaHost = instanciaExistente.PortaHost,
                    Mensagem = "Laboratório já está em execução na VPN!"
                };
            }
            instanciaExistente.Status = "Finalizado";
            await context.SaveChangesAsync();
        }

        int moduloOrdem = 0;
        if (lab.ModuloId.HasValue)
        {
            var mod = await context.Modulos.FindAsync(lab.ModuloId.Value);
            if (mod != null) moduloOrdem = mod.Ordem;
        }
        if (moduloOrdem == 0 && !string.IsNullOrWhiteSpace(lab.ParametrosAmbiente))
        {
            var m = Regex.Match(lab.ParametrosAmbiente, @"LAB_MODULO=(\d+)");
            if (m.Success) int.TryParse(m.Groups[1].Value, out moduloOrdem);
        }

        try
        {
            string? labSlug = null;
            if (!string.IsNullOrWhiteSpace(lab.ParametrosAmbiente))
            {
                var sm = Regex.Match(lab.ParametrosAmbiente, @"LAB_SLUG=([a-zA-Z0-9_-]+)");
                if (sm.Success) labSlug = sm.Groups[1].Value;
            }
            using var req = CreateRequest(HttpMethod.Post, "/start", new { modulo_ordem = moduloOrdem, lab_slug = labSlug ?? "", user_id = usuarioId });
            using var res = await SharedHttp.SendAsync(req);
            var doc = await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync());
            var root = doc.RootElement;

            bool sucesso = root.TryGetProperty("sucesso", out var sProp) && sProp.GetBoolean();
            string msg = root.TryGetProperty("mensagem", out var mProp) ? (mProp.GetString() ?? "") : "";
            if (!sucesso)
            {
                return new ResultadoDocker { Sucesso = false, Mensagem = string.IsNullOrEmpty(msg) ? "Falha ao iniciar laboratório." : msg };
            }

            string cid = root.GetProperty("container_id").GetString() ?? "";
            int portaHost = root.GetProperty("porta_host").GetInt32();

            var novaInstancia = new InstanciaLaboratorio
            {
                LaboratorioId = lab.Id,
                UsuarioId = usuarioId,
                ContainerId = cid,
                PortaHost = portaHost,
                Status = "Executando",
                IniciadoEm = DateTime.UtcNow,
                ExpiraEm = DateTime.UtcNow.AddMinutes(lab.TempoLimiteMinutos > 0 ? lab.TempoLimiteMinutos : 60),
                Resolvido = false
            };

            context.InstanciasLaboratorios.Add(novaInstancia);
            await context.SaveChangesAsync();

            return new ResultadoDocker
            {
                Sucesso = true,
                ContainerId = cid,
                PortaHost = portaHost,
                Mensagem = msg
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao chamar LabRunner /start");
            return new ResultadoDocker { Sucesso = false, Mensagem = "Erro de comunicação com o serviço de laboratórios." };
        }
    }

    public async Task<bool> PararLaboratorioAsync(string containerId)
    {
        if (string.IsNullOrWhiteSpace(containerId) || !ContainerIdRegex.IsMatch(containerId)) return false;

        try
        {
            using var req = CreateRequest(HttpMethod.Post, "/stop", new { container_id = containerId });
            using var res = await SharedHttp.SendAsync(req);

            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AvaContext>();
            var instancias = await context.InstanciasLaboratorios
                .Where(i => i.ContainerId == containerId && i.Status == "Executando")
                .ToListAsync();
            foreach (var inst in instancias) inst.Status = "Finalizado";
            await context.SaveChangesAsync();

            return res.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao parar lab {ContainerId}", containerId);
            return false;
        }
    }

    public async Task<bool> IsContainerExecutandoAsync(string containerId)
    {
        if (string.IsNullOrWhiteSpace(containerId) || !ContainerIdRegex.IsMatch(containerId)) return false;

        try
        {
            using var req = CreateRequest(HttpMethod.Get, $"/status/{containerId}");
            using var res = await SharedHttp.SendAsync(req);
            if (!res.IsSuccessStatusCode) return false;
            var doc = await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync());
            return doc.RootElement.TryGetProperty("running", out var rProp) && rProp.GetBoolean();
        }
        catch
        {
            return false;
        }
    }

    public async Task LimparInstanciasExpiradasAsync()
    {
        if (string.IsNullOrWhiteSpace(RunnerUrl) || string.IsNullOrWhiteSpace(RunnerToken))
            return;

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AvaContext>();
            var agora = DateTime.UtcNow;
            var expiradas = await context.InstanciasLaboratorios
                .Where(i => i.Status == "Executando" && i.ExpiraEm < agora)
                .ToListAsync();

            foreach (var inst in expiradas)
            {
                if (!string.IsNullOrWhiteSpace(inst.ContainerId) && ContainerIdRegex.IsMatch(inst.ContainerId))
                {
                    using var req = CreateRequest(HttpMethod.Post, "/stop", new { container_id = inst.ContainerId });
                    await SharedHttp.SendAsync(req);
                }
                inst.Status = "Expirado";
            }

            if (expiradas.Any())
                await context.SaveChangesAsync();

            using var cleanReq = CreateRequest(HttpMethod.Post, "/cleanup", new { });
            await SharedHttp.SendAsync(cleanReq);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro na limpeza periódica de laboratórios");
        }
    }
}
