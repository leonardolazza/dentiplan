using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using BudgetManager.Models.Entities;

namespace BudgetManager.Models.Data
{
    /// <summary>
    /// Carga un set de datos ficticios para probar la app durante el desarrollo (se invoca solo
    /// en compilación DEBUG desde <c>Program.Main</c>). Solo actúa sobre una base SIN clientes
    /// (ni activos ni dados de baja), de modo que nunca mezcla ni pisa datos reales.
    /// Cubre los casos de uso principales: deudores (incluso con aviso en el mes actual),
    /// presupuestos saldados, presupuestos sin pagos, cuotas, pagos del mes y anotaciones.
    /// </summary>
    public static class DatosDePrueba
    {
        /// <summary>
        /// Inserta los datos de prueba si la base no tiene ningún cliente.
        /// </summary>
        /// <param name="ctx">Contexto sobre la base a poblar.</param>
        /// <param name="hoy">Fecha de referencia (permite tests deterministas). Los pagos nunca
        /// quedan en el futuro y los meses de aviso se calculan relativos a esta fecha.</param>
        /// <returns>true si cargó datos; false si la base ya tenía clientes.</returns>
        public static bool CargarSiVacia(BudgetDbContext ctx, DateTime hoy)
        {
            if (ctx.Clientes.IgnoreQueryFilters().Any())
                return false;

            hoy = hoy.Date;
            int Mes(int desplazamiento) => ((hoy.Month - 1 + desplazamiento) % 12 + 12) % 12 + 1;
            var inicioMes = new DateTime(hoy.Year, hoy.Month, 1);

            var clientes = new List<Cliente>
            {
                Cli("María José González", "11-4532-7781", "28456123"),
                Cli("Juan Carlos Pérez", "11-6234-1190", "30112456"),
                Cli("Lucía Fernández", "221-455-3021", "35789012"),
                Cli("Martín Rodríguez", "11-3345-8876", "27654321"),
                Cli("Sofía Martínez", "11-5567-2234", "40123987"),
                Cli("Diego Alejandro López", "223-478-9900", "33221100"),
                Cli("Valentina Gómez", "11-2290-4455", "42876543"),
                Cli("Roberto Díaz", "11-7788-3312", "20345678"),
                Cli("Camila Sánchez", "221-612-7745", "38901234"),
                Cli("Federico Romero", "11-4401-9987", "31567890"),
                Cli("Ana Laura Torres", "11-6655-1203", "29876012"),
                Cli("Ignacio Álvarez", "11-3012-5566", "36450987"),
            };

            // 0 María: endodoncia en curso, deudora con aviso este mes.
            var p = Pres(clientes[0], "Tratamiento de conducto pieza 36", "03.02 - Tratamiento multirradicular (dos conductos)",
                235084m, Mes(0), "En Curso", "Dra. Laura Méndez");
            Cuota(p, "Seña", inicioMes.AddDays(-20), 80000m, "Efectivo");
            Cuota(p, "Cuota 1", hoy.AddDays(10), 77542m, "Transferencia");
            Cuota(p, "Cuota 2", hoy.AddDays(40), 77542m, "Transferencia");
            Pago(p, 80000m, hoy.AddDays(-35));
            Pago(p, 50000m, inicioMes);
            Nota(clientes[0], "Alérgica a la penicilina.", hoy.AddDays(-40));
            Nota(clientes[0], "Prefiere turnos por la tarde.", hoy.AddDays(-10));

            // 1 Juan Carlos: composite, saldado.
            p = Pres(clientes[1], "Restauración con composite pieza 14", "02.06 - Composite Compuesto",
                149152m, Mes(-1), "Saldado", "Dr. Pablo Ruiz");
            Pago(p, 100000m, hoy.AddDays(-50));
            Pago(p, 49152m, hoy.AddDays(-20));

            // 2 Lucía: consulta + composite, dos presupuestos (uno saldado, otro sin pagos).
            p = Pres(clientes[2], "Examen y plan de tratamiento", "01.01 - Examen-Diagnóstico-Fichado y Plan de Tratamiento",
                45941m, Mes(-2), "Saldado", "Dra. Laura Méndez");
            Pago(p, 45941m, hoy.AddDays(-70));
            p = Pres(clientes[2], "Composite simple piezas 21 y 22", "02.05 - Composite Simple",
                180224m, Mes(1), "Presupuestado", "Dra. Laura Méndez");
            Cuota(p, "Seña", hoy.AddDays(7), 60000m, "Efectivo");
            Cuota(p, "Cuota 1", hoy.AddDays(37), 120224m, "Tarjeta");

            // 3 Martín: endodoncia de tres conductos, deudor con aviso este mes.
            p = Pres(clientes[3], "Endodoncia molar 46", "03.03 - Tratamiento multirradicular (tres conductos)",
                283162m, Mes(0), "Aceptado", "Dr. Pablo Ruiz");
            Cuota(p, "Seña", hoy.AddDays(-15), 100000m, "Transferencia");
            Cuota(p, "Cuota 1", hoy.AddDays(15), 91581m, "Transferencia");
            Cuota(p, "Cuota 2", hoy.AddDays(45), 91581m, "Transferencia");
            Pago(p, 100000m, hoy.AddDays(-15) < inicioMes ? inicioMes : hoy.AddDays(-15));
            Nota(clientes[3], "Hipertenso, consultar medicación antes de anestesiar.", hoy.AddDays(-16));

            // 4 Sofía: urgencia, sin pagos (presupuesto recién hecho).
            p = Pres(clientes[4], "Consulta de urgencia por dolor", "01.04 - Consultas de Urgencias. Prestación que no constituye paso intermedio y/o final de tratamiento",
                49893m, Mes(0), "Presupuestado", "Dra. Laura Méndez");

            // 5 Diego: reconstrucción de ángulo, deudor de meses anteriores.
            p = Pres(clientes[5], "Reconstrucción ángulo pieza 11", "02.08 - Reconstrucción de ángulo dientes anteriores",
                159691m, Mes(-1), "En Curso", "Dr. Pablo Ruiz");
            Cuota(p, "Seña", hoy.AddDays(-45), 50000m, "Efectivo");
            Cuota(p, "Cuota 1", hoy.AddDays(-15), 54845m, "Efectivo");
            Cuota(p, "Cuota 2", hoy.AddDays(15), 54846m, "Efectivo");
            Pago(p, 50000m, hoy.AddDays(-45));
            Nota(clientes[5], "No vino al último turno, volver a llamar.", hoy.AddDays(-5));

            // 6 Valentina: biopulpectomía, saldada este mes.
            p = Pres(clientes[6], "Biopulpectomía parcial pieza 75", "03.05 - Biopulpectomía parcial",
                112862m, Mes(0), "Saldado", "Dra. Laura Méndez");
            Pago(p, 112862m, inicioMes);
            Nota(clientes[6], "Paciente pediátrica, viene con la madre.", hoy.AddDays(-3));

            // 7 Roberto: endodoncia de cuatro conductos, deudor con aviso el mes que viene.
            p = Pres(clientes[7], "Endodoncia molar 17", "03.04 - Tratamiento multirradicular (cuatro conductos)",
                329900m, Mes(1), "En Curso", "Dr. Pablo Ruiz");
            Cuota(p, "Seña", hoy.AddDays(-30), 129900m, "Transferencia");
            Cuota(p, "Cuota 1", hoy.AddDays(30), 100000m, "Transferencia");
            Cuota(p, "Cuota 2", hoy.AddDays(60), 100000m, "Transferencia");
            Pago(p, 129900m, hoy.AddDays(-30));

            // 8 Camila: unirradicular, saldada hace meses.
            p = Pres(clientes[8], "Tratamiento de conducto pieza 12", "03.01 - Tratamiento unirradicular",
                166346m, Mes(-3), "Saldado", "Dra. Laura Méndez");
            Pago(p, 80000m, hoy.AddDays(-100));
            Pago(p, 86346m, hoy.AddDays(-80));

            // 9 Federico: visita a domicilio + composite globalizado, deudor con aviso este mes.
            p = Pres(clientes[9], "Visita a domicilio", "01.03 - Vista a Domicilio",
                67673m, Mes(-1), "Saldado", "Dr. Pablo Ruiz");
            Pago(p, 67673m, hoy.AddDays(-25));
            p = Pres(clientes[9], "Composite globalizado pieza 26", "02.07 - Composite globalizado por cavidad",
                149152m, Mes(0), "Aceptado", "Dr. Pablo Ruiz");
            Cuota(p, "Seña", hoy, 49152m, "Tarjeta");
            Cuota(p, "Cuota 1", hoy.AddDays(30), 100000m, "Tarjeta");
            Pago(p, 49152m, hoy);

            // 10 Ana Laura: consulta nocturna, sin pagos, aviso en dos meses.
            p = Pres(clientes[10], "Consulta en feriado", "01.02 - Consulta nocturna. Domingos y Feriados",
                49893m, Mes(2), "Presupuestado", "Dra. Laura Méndez");

            // 11 Ignacio: composite compuesto, pago parcial en el mes.
            p = Pres(clientes[11], "Composite compuesto pieza 37", "02.06 - Composite Compuesto",
                149152m, Mes(0), "En Curso", "Dra. Laura Méndez");
            Cuota(p, "Seña", inicioMes, 75000m, "Efectivo");
            Cuota(p, "Cuota 1", hoy.AddDays(20), 74152m, "Efectivo");
            Pago(p, 75000m, inicioMes);

            ctx.Clientes.AddRange(clientes);
            ctx.SaveChanges();
            return true;
        }

        private static Cliente Cli(string nombre, string contacto, string dni) =>
            new() { Nombre = nombre, Contacto = contacto, Dni = dni };

        private static Presupuesto Pres(Cliente c, string descripcion, string tratamiento, decimal monto,
            int mesAviso, string estado, string doctor)
        {
            var p = new Presupuesto
            {
                Descripcion = descripcion,
                Tratamiento = tratamiento,
                MontoTotal = monto,
                MesAviso = mesAviso,
                Estado = estado,
                Doctor = doctor,
                ValidezDias = 15
            };
            c.Presupuestos.Add(p);
            return p;
        }

        private static void Cuota(Presupuesto p, string concepto, DateTime fecha, decimal monto, string modalidad) =>
            p.Cuotas.Add(new Cuota { Concepto = concepto, FechaLimite = fecha, Monto = monto, Modalidad = modalidad });

        private static void Pago(Presupuesto p, decimal monto, DateTime fecha) =>
            p.Pagos.Add(new Pago { MontoPagado = monto, FechaPago = fecha });

        private static void Nota(Cliente c, string texto, DateTime fecha) =>
            c.Anotaciones.Add(new Anotacion { Texto = texto, FechaRegistro = fecha });
    }
}
