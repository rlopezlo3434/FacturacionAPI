using Microsoft.Extensions.Hosting;

namespace FacturacionAPI.Services
{
    /// <summary>
    /// Barrida adicional a las 4:00 am: reintenta enviar a Nubefact cualquier documento
    /// pendiente (Nota de Crédito o Anulación) que haya quedado en DocumentosPendientesEnvio
    /// tras la corrida de las 3am (EnvioPendientesDailyJob). No hace polling continuo.
    /// </summary>
    public class EnvioPendientesDailyJob4Am : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<EnvioPendientesDailyJob4Am> _logger;

        public EnvioPendientesDailyJob4Am(IServiceScopeFactory scopeFactory, ILogger<EnvioPendientesDailyJob4Am> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var delay = TiempoHastaLas4Am();
                _logger.LogInformation("EnvioPendientesDailyJob4Am: próxima ejecución en {minutos} minutos (04:00 am).", (int)delay.TotalMinutes);

                try
                {
                    await Task.Delay(delay, stoppingToken);
                }
                catch (TaskCanceledException)
                {
                    break;
                }

                if (stoppingToken.IsCancellationRequested) break;

                await ProcesarPendientesAsync();
            }
        }

        private static TimeSpan TiempoHastaLas4Am()
        {
            var ahora = DateTime.Now;
            var hoyA4am = ahora.Date.AddHours(4);
            var proxima4am = ahora < hoyA4am ? hoyA4am : hoyA4am.AddDays(1);
            return proxima4am - ahora;
        }

        private async Task ProcesarPendientesAsync()
        {
            using var scope = _scopeFactory.CreateScope();
            var envioService = scope.ServiceProvider.GetRequiredService<EnvioDocumentosPendientesService>();

            try
            {
                // null = procesa los pendientes de todos los establecimientos
                var resumen = await envioService.EnviarPendientesAsync(null);

                _logger.LogInformation(
                    "EnvioPendientesDailyJob4Am: procesados {Total}, enviados {Enviados}, errores {Errores}.",
                    resumen.TotalProcesados, resumen.Enviados, resumen.Errores);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "EnvioPendientesDailyJob4Am: error al procesar documentos pendientes.");
            }
        }
    }
}
