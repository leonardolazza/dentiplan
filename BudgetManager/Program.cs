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
    /// <summary>
    /// Punto de entrada principal de la aplicación.
    /// </summary>
    [STAThread]
    static void Main()
    {
        ConfigurarCultura();
        
        // Registrar el capturador global de excepciones centralizado
        GlobalExceptionHandler.GlobalExceptionHandler.Attach();

        // Registrar el resolvedor de fuentes para PdfSharp 6 en Windows
        PdfSharp.Fonts.GlobalFontSettings.FontResolver = new WindowsFontResolver();
        
        // Cargar precios de aranceles editados (aranceles.json) antes de armar la UI,
        // para que el autocompletado y la sugerencia de monto usen los precios vigentes.
        CatalogoTratamientos.CargarOverrides();
        // Inicializar Entity Framework Core: Migrate() crea la base de datos SQLite si no
        // existe (instalacion fresca) y aplica migraciones pendientes. NO se usa CanConnect()
        // antes: en SQLite, sobre una BD nueva inexistente CanConnect() devuelve false y la
        // app cerraria con un error enganoso en la primera ejecucion. Migrate() crea el archivo.
        try
        {
            using (var context = new BudgetDbContext())
            {
                context.Database.Migrate();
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
        IBackupService backupService = new BackupService();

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
        var anotacionController = new AnotacionController(anotacionService, createAnotacionValidator);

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
    internal static void ConfigurarCultura()
    {
        var esAr = new System.Globalization.CultureInfo("es-AR");
        System.Threading.Thread.CurrentThread.CurrentCulture = esAr;
        System.Threading.Thread.CurrentThread.CurrentUICulture = esAr;
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = esAr;
        System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = esAr;
    }
}