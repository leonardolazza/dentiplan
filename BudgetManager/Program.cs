using System;
using System.IO;
using Microsoft.EntityFrameworkCore;
using BudgetManager.GlobalExceptionHandler;
using BudgetManager.Models.Catalogos;
using BudgetManager.Models.Data;
using BudgetManager.Models.DTOs;
using BudgetManager.Models.Validators;
using BudgetManager.Repositories.Implementations;
using BudgetManager.Repositories.Interfaces;
using BudgetManager.Services.Implementations;
using BudgetManager.Services.Interfaces;
using BudgetManager.Controllers;

namespace BudgetManager;

public static class Program
{
    /// <summary>Nombre del Mutex de instancia única (ID-005). Versionado para permitir
    /// coexistencia de versiones distintas si hiciera falta.</summary>
    internal static readonly string NombreMutexInstancia = "DentiPlan-SingleInstance-v1";

    /// <summary>
    /// ID-005: detecta si ya hay otra instancia de la app corriendo en la PC (mismo mutex
    /// nombrado). Devuelve true si ya existe y deja <paramref name="mutex"/> en null; si esta
    /// es la primera instancia, retorna false y <paramref name="mutex"/> queda tomado (debe
    /// liberarse al cerrar). Si el mutex no se puede crear (p.ej. lo bloquea un antivirus),
    /// se registra y se devuelve false para NO impedir el arranque.
    /// </summary>
    internal static bool YaHayInstanciaActiva(out Mutex? mutex)
    {
        mutex = null;
        try
        {
            mutex = new Mutex(true, NombreMutexInstancia, out bool creado);
            if (creado) return false;   // esta es la primera instancia: mantenemos el mutex tomado
            // Ya existe otra instancia: no somos dueños de este mutex, lo liberamos para
            // no interferir con la instancia activa y devolvemos null.
            try { mutex.Close(); } catch { /* ignore */ }
            mutex = null;
            return true;
        }
        catch (Exception ex)
        {
            // No bloquear el arranque si el mutex no se puede crear (antivirus/permisos).
            try { GlobalExceptionHandler.GlobalExceptionHandler.RegistrarLogPublico(ex, "SingleInstance"); } catch { /* ignore */ }
            mutex = null;
            return false;
        }
    }

    /// <summary>
    /// ID-005: trae la instancia ya abierta al frente (P/Invoke a la ventana principal).
    /// Si no encuentra la ventana, no hace nada. No es crítico: el objetivo es evitar dos
    /// procesos, no forzar el foco.
    /// </summary>
    internal static void TraerInstanciaExistenteAlFrente()
    {
        try
        {
            var actual = GetForegroundWindow();
            if (actual != IntPtr.Zero) SetForegroundWindow(actual);
        }
        catch { /* best-effort */ }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    /// <summary>
    /// Punto de entrada principal de la aplicación.
    /// </summary>
    [STAThread]
    static void Main()
    {
        ConfigurarCultura();
        ConfigurarIdiomaWpf();

        // ID-005: instancia unica. Si ya corre, traerla al frente y salir (evita dos .db
        // SQLite abiertas en la misma PC -> lock/contention/corrupcion).
        if (YaHayInstanciaActiva(out var mutexInstancia))
        {
            TraerInstanciaExistenteAlFrente();
            return;
        }

        try
        {
            // Registrar el capturador global de excepciones centralizado
            GlobalExceptionHandler.GlobalExceptionHandler.Attach();

            // Registrar el resolvedor de fuentes para PdfSharp 6 en Windows
            PdfSharp.Fonts.GlobalFontSettings.FontResolver = new WindowsFontResolver();

            // Cargar precios de aranceles editados (aranceles.json) antes de armar la UI,
            // para que el autocompletado y la sugerencia de monto usen los precios vigentes.
            CatalogoTratamientos.CargarOverrides();
            ConsultorioConfigService.Cargar();

            // ID-006: crear las carpetas de trabajo (DB, logs, backups) antes de Migrate().
            // Si %LocalAppData%/DentiPlan no existe o no se puede crear, el mensaje al usuario
            // (abajo) muestra AppPaths.DatabasePath real, no vacia.
            AppPaths.EnsureDirectories();

            // Inicializar Entity Framework Core: Migrate() crea la base de datos SQLite si no
            // existe (instalacion fresca) y aplica migraciones pendientes. NO se usa CanConnect()
            // antes: en SQLite, sobre una BD nueva inexistente CanConnect() devuelve false y la
            // app cerraria con un error enganoso en la primera ejecucion. Migrate() crea el archivo.
            using (var context = new BudgetDbContext())
            {
                context.Database.Migrate();
#if DEBUG
                // Solo al depurar: si la BD no tiene ningún cliente, cargar datos ficticios
                // para probar la app. En Release (instalador) este bloque no existe.
                DatosDePrueba.CargarSiVacia(context, DateTime.Today);
#endif
            }
        }
        catch (Exception ex)
        {
            try { File.AppendAllText(AppPaths.ErrorLogPath,
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] DB init failed: {ex}\n"); } catch { /* ignore */ }
            System.Windows.MessageBox.Show(
                $"No se pudo inicializar la base de datos: {ex.Message}\n\n" +
                $"Ubicación esperada: {AppPaths.DatabasePath}\n" +
                "Verifique que la carpeta tenga permisos de escritura y que el disco no esté lleno. " +
                "La aplicación se cerrará.",
                "Error de base de datos",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Error);
            return;
        }
        finally
        {
            // ID-005: liberar el mutex de instancia unica al cerrar la app (normal o por error).
            try { mutexInstancia?.ReleaseMutex(); } catch { /* ignore */ }
            try { mutexInstancia?.Close(); } catch { /* ignore */ }
        }

        // 1. Repositorios
        IClienteRepository clienteRepository = new ClienteRepository();
        IPresupuestoRepository presupuestoRepository = new PresupuestoRepository();
        IPagoRepository pagoRepository = new PagoRepository();
        IAnotacionRepository anotacionRepository = new AnotacionRepository();
        ICuotaRepository cuotaRepository = new CuotaRepository();

        // 1b. Unidad de trabajo (transacciones compartidas entre repositorios)
        IUnitOfWorkFactory uowFactory = new UnitOfWorkFactory();

        // 2. Servicios de Negocio
        IClienteService clienteService = new ClienteService(clienteRepository, presupuestoRepository, pagoRepository, anotacionRepository, cuotaRepository, uowFactory);
        IPresupuestoService presupuestoService = new PresupuestoService(clienteRepository, presupuestoRepository, pagoRepository, cuotaRepository, uowFactory);
        IPagoService pagoService = new PagoService(pagoRepository, presupuestoRepository, uowFactory);
        IAnotacionService anotacionService = new AnotacionService(anotacionRepository, clienteRepository);
        IBackupService backupService = new BackupService(diasHistorico: BackupService.DiasHistoricoPorDefecto);

        // 3. Validadores FluentValidation para DTOs
        var createClienteValidator = new CreateClienteDtoValidator();
        var updateDniValidator = new UpdateClienteDniDtoValidator();
        var createPresupuestoValidator = new CreatePresupuestoDtoValidator();
        var updatePresupuestoValidator = new UpdatePresupuestoDtoValidator();
        var createUnificadoValidator = new CreatePresupuestoUnificadoDtoValidator();
        var createPagoValidator = new CreatePagoDtoValidator();
        var createAnotacionValidator = new CreateAnotacionDtoValidator();

        // 4. Controladores MVC
        var clienteController = new ClienteController(clienteService, createClienteValidator, updateDniValidator);
        var presupuestoController = new PresupuestoController(presupuestoService, createPresupuestoValidator, updatePresupuestoValidator, createUnificadoValidator);
        var pagoController = new PagoController(pagoService, createPagoValidator);
        var anotacionController = new AnotacionController(anotacionService, createAnotacionValidator, new UpdateAnotacionDtoValidator());

        // 5. Presentación (WPF MainWindow)
        var app = new System.Windows.Application();
        var mainWindow = new MainWindow(clienteController, presupuestoController, pagoController, anotacionController, backupService);
        app.Run(mainWindow);
    }

    /// <summary>
    /// Fija la cultura de la app a es-AR en TODOS los hilos del proceso (ID-004), no solo el
    /// hilo main. En la PC de otro cliente el SO puede ser en-US (o cualquier otro) y un hilo
    /// del pool (Task.Run/SafeAsync) heredaría esa cultura, rompiendo el parseo/formato de
    /// montos. DefaultThreadCurrentCulture/UICulture aplica a los hilos nuevos del proceso,
    /// de modo que ToString("C2") y similares siempre usen es-AR sin depender del SO.
    /// </summary>
    /// <summary>
    /// WPF no usa la cultura del hilo para los bindings: formatea con el idioma del elemento,
    /// que por defecto es en-US. Por eso el listado mostraba "$304,278.00" mientras las
    /// tarjetas mostraban "$ 454.278,00". Esto fija es-AR para todos los controles.
    /// Se llama una sola vez, antes de crear cualquier ventana (OverrideMetadata no admite
    /// una segunda llamada).
    /// </summary>
    internal static void ConfigurarIdiomaWpf()
    {
        System.Windows.FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(System.Windows.FrameworkElement),
            new System.Windows.FrameworkPropertyMetadata(
                System.Windows.Markup.XmlLanguage.GetLanguage("es-AR")));
    }

    internal static void ConfigurarCultura()
    {
        var esAr = new System.Globalization.CultureInfo("es-AR");
        System.Threading.Thread.CurrentThread.CurrentCulture = esAr;
        System.Threading.Thread.CurrentThread.CurrentUICulture = esAr;
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = esAr;
        System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = esAr;
    }
}