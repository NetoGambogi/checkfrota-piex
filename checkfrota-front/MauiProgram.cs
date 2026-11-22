using checkfrota_front.Services;
using checkfrota_front.ViewModels;
using Microsoft.Extensions.Logging;

namespace checkfrota_front
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                    fonts.AddFont("fa-solid-900.ttf", "FontAwesomeSolid");
                })
                .ConfigureMauiHandlers(handlers =>
                {
#if ANDROID
                    // Botões OK/Cancelar do seletor de data legíveis no tema escuro.
                    handlers.AddHandler<DatePicker, checkfrota_front.Platforms.Android.Handlers.DatePickerComBotoesVisiveisHandler>();
#endif
                });

#if DEBUG
    		builder.Logging.AddDebug();
#endif
            builder.Services.AddTransient<SessaoExpiradaHandler>();
            builder.Services.AddHttpClient<ApiAuthService>()
                .AddHttpMessageHandler<SessaoExpiradaHandler>();

            // Modo offline do motorista: cache das consultas e fila dos registros feitos sem rede.
            builder.Services.AddSingleton<CacheLocal>();
            builder.Services.AddSingleton<FilaOffline>();
            builder.Services.AddSingleton<SincronizacaoService>();

#if ANDROID
            builder.Services.AddSingleton<IGoogleAuthService, checkfrota_front.Platforms.Android.Services.GoogleAuthService>();
            builder.Services.AddSingleton<IPushNotificationService, checkfrota_front.Platforms.Android.Services.PushNotificationService>();
            builder.Services.AddSingleton<ISincronizacaoSegundoPlano, checkfrota_front.Platforms.Android.Services.SincronizacaoSegundoPlano>();
#elif WINDOWS
            builder.Services.AddSingleton<IGoogleAuthService, checkfrota_front.Platforms.Windows.Services.GoogleAuthService>();
            builder.Services.AddSingleton<IPushNotificationService, checkfrota_front.Platforms.Windows.Services.PushNotificationService>();
#endif

            builder.Services.AddSingleton<NotificacaoService>();
            builder.Services.AddTransient<NotificacoesViewModel>();
            builder.Services.AddTransient<Views.NotificacoesPage>();

            builder.Services.AddTransient<LoginViewModel>();
            builder.Services.AddTransient<Views.LoginPage>();

            builder.Services.AddTransient<PendingApprovalViewModel>();
            builder.Services.AddTransient<Views.PendingApprovalPage>();

            builder.Services.AddTransient<PerfilViewModel>();
            builder.Services.AddTransient<Views.PerfilPage>();

            builder.Services.AddTransient<DashboardService>();
            builder.Services.AddTransient<FinanceiroDashboardViewModel>();
            builder.Services.AddTransient<FrotaDashboardViewModel>();
            builder.Services.AddTransient<DashboardViewModel>();
            builder.Services.AddTransient<Views.DashboardPage>();

            builder.Services.AddTransient<UserManagementService>();
            builder.Services.AddTransient<UserManagementViewModel>();
            builder.Services.AddTransient<Views.UserManagementPage>();

            builder.Services.AddTransient<MotoristaService>();
            builder.Services.AddTransient<MotoristaHomeViewModel>();
            builder.Services.AddTransient<Views.MotoristaHomePage>();

            builder.Services.AddTransient<FrotaHomeViewModel>();
            builder.Services.AddTransient<Views.FrotaHomePage>();

            builder.Services.AddTransient<FinanceiroHomeViewModel>();
            builder.Services.AddTransient<Views.FinanceiroHomePage>();

            builder.Services.AddTransient<CategoriaFinanceiraService>();
            builder.Services.AddTransient<CategoriaFinanceiraManagementViewModel>();
            builder.Services.AddTransient<Views.CategoriaFinanceiraManagementPage>();
            builder.Services.AddTransient<CategoriaFinanceiraFormViewModel>();
            builder.Services.AddTransient<Views.CategoriaFinanceiraFormPage>();

            builder.Services.AddTransient<FormaPagamentoService>();
            builder.Services.AddTransient<FormaPagamentoManagementViewModel>();
            builder.Services.AddTransient<Views.FormaPagamentoManagementPage>();
            builder.Services.AddTransient<FormaPagamentoFormViewModel>();
            builder.Services.AddTransient<Views.FormaPagamentoFormPage>();

            builder.Services.AddTransient<MovimentacaoFinanceiraService>();
            builder.Services.AddTransient<MovimentacaoFinanceiraManagementViewModel>();
            builder.Services.AddTransient<Views.MovimentacaoFinanceiraManagementPage>();
            builder.Services.AddTransient<MovimentacaoFinanceiraFormViewModel>();
            builder.Services.AddTransient<Views.MovimentacaoFinanceiraFormPage>();
            builder.Services.AddTransient<ComprovanteViewerViewModel>();
            builder.Services.AddTransient<Views.ComprovanteViewerPage>();

            builder.Services.AddTransient<FinanciamentoService>();
            builder.Services.AddTransient<FinanciamentoManagementViewModel>();
            builder.Services.AddTransient<Views.FinanciamentoManagementPage>();
            builder.Services.AddTransient<FinanciamentoFormViewModel>();
            builder.Services.AddTransient<Views.FinanciamentoFormPage>();
            builder.Services.AddTransient<FinanciamentoDetalheViewModel>();
            builder.Services.AddTransient<Views.FinanciamentoDetalhePage>();

            builder.Services.AddTransient<VeiculoService>();
            builder.Services.AddTransient<VeiculoManagementViewModel>();
            builder.Services.AddTransient<Views.VeiculoManagementPage>();
            builder.Services.AddTransient<VeiculoFormViewModel>();
            builder.Services.AddTransient<Views.VeiculoFormPage>();

            builder.Services.AddTransient<ManutencaoService>();
            builder.Services.AddTransient<ManutencaoManagementViewModel>();
            builder.Services.AddTransient<Views.ManutencaoManagementPage>();
            builder.Services.AddTransient<ManutencaoFormViewModel>();
            builder.Services.AddTransient<Views.ManutencaoFormPage>();

            builder.Services.AddTransient<RotaService>();
            builder.Services.AddTransient<RotaManagementViewModel>();
            builder.Services.AddTransient<Views.RotaManagementPage>();
            builder.Services.AddTransient<RotaFormViewModel>();
            builder.Services.AddTransient<Views.RotaFormPage>();

            builder.Services.AddTransient<LancamentoFinanceiroSection>();
            builder.Services.AddTransient<ComprovanteSection>();

            builder.Services.AddTransient<ViagemService>();
            builder.Services.AddTransient<ViagemManagementViewModel>();
            builder.Services.AddTransient<Views.ViagemManagementPage>();
            builder.Services.AddTransient<ViagemFormViewModel>();
            builder.Services.AddTransient<Views.ViagemFormPage>();

            builder.Services.AddTransient<AbastecimentoService>();
            builder.Services.AddTransient<AbastecimentoManagementViewModel>();
            builder.Services.AddTransient<Views.AbastecimentoManagementPage>();
            builder.Services.AddTransient<AbastecimentoFormViewModel>();
            builder.Services.AddTransient<Views.AbastecimentoFormPage>();

            builder.Services.AddTransient<MinhasViagensViewModel>();
            builder.Services.AddTransient<Views.MinhasViagensPage>();
            builder.Services.AddTransient<ConcluirViagemViewModel>();
            builder.Services.AddTransient<Views.ConcluirViagemPage>();
            builder.Services.AddTransient<MeusAbastecimentosViewModel>();
            builder.Services.AddTransient<Views.MeusAbastecimentosPage>();
            builder.Services.AddTransient<MotoristaAbastecimentoFormViewModel>();
            builder.Services.AddTransient<Views.MotoristaAbastecimentoFormPage>();
            builder.Services.AddTransient<MotoristaOcorrenciaFormViewModel>();
            builder.Services.AddTransient<Views.MotoristaOcorrenciaFormPage>();
            builder.Services.AddTransient<MinhasOcorrenciasViewModel>();
            builder.Services.AddTransient<Views.MinhasOcorrenciasPage>();

            builder.Services.AddTransient<OcorrenciaService>();
            builder.Services.AddTransient<OcorrenciaManagementViewModel>();
            builder.Services.AddTransient<Views.OcorrenciaManagementPage>();
            builder.Services.AddTransient<OcorrenciaDetalheViewModel>();
            builder.Services.AddTransient<Views.OcorrenciaDetalhePage>();
            builder.Services.AddTransient<NotificacoesViewModel>();
            builder.Services.AddTransient<Views.NotificacoesPage>();

            return builder.Build();
        }
    }
}
