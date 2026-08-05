using System;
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

static class Program
{
    /// <summary>
    /// Punto de entrada principal de la aplicación.
    /// </summary>
    [STAThread]
    static void Main()
    {
        System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("es-AR");
        System.Threading.Thread.CurrentThread.CurrentUICulture = new System.Globalization.CultureInfo("es-AR");
        
        // Registrar el capturador global de excepciones centralizado
        GlobalExceptionHandler.GlobalExceptionHandler.Attach();

        // Registrar el resolvedor de fuentes para PdfSharp 6 en Windows
        PdfSharp.Fonts.GlobalFontSettings.FontResolver = new WindowsFontResolver();
        
        // Cargar precios de aranceles editados (aranceles.json) antes de armar la UI,
        // para que el autocompletado y la sugerencia de monto usen los precios vigentes.
        CatalogoTratamientos.CargarOverrides();
        // Inicializar Entity Framework Core (aplica migraciones pendientes)
        // y verificar conectividad con la base de datos antes de mostrar la interfaz.
        try
        {
            using (var context = new BudgetDbContext())
            {
                if (!context.Database.CanConnect())
                {
                    System.Windows.MessageBox.Show(
                        "No se pudo conectar con la base de datos (SQL Server Express).\n\n" +
                        "Verifique que el servicio SQL Server (.\\)SQLEXPRESS esté iniciado y que la base de datos 'BudgetManagerDb' exista.\n\n" +
                        "La aplicación se cerrará.",
                        "Error de conexión a la base de datos",
                        System.Windows.MessageBoxButton.OK,
                        System.Windows.MessageBoxImage.Error);
                    return;
                }

                context.Database.Migrate();
            }
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                $"No se pudo inicializar la base de datos: {ex.Message}\n\n" +
                "Verifique que SQL Server Express esté disponible. La aplicación se cerrará.",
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
        IPagoService pagoService = new PagoService(pagoRepository, presupuestoRepository);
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
}