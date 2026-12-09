using System;

namespace BudgetManager.Models.Entities
{
    public class Anotacion
    {
        public int Id { get; set; }
        public int IdCliente { get; set; }
        public string Texto { get; set; } = string.Empty;
        public DateTime FechaRegistro { get; set; } = DateTime.Now;
        public bool Activo { get; set; } = true;

        /// <summary>Tipo de nota (ver <see cref="TiposAnotacion"/>). Las notas anteriores quedan como General.</summary>
        public string Tipo { get; set; } = TiposAnotacion.General;

        /// <summary>
        /// Columna heredada de las alertas fijadas, que se quitaron de la app. Se conserva solo para
        /// no tener que migrar la base; la aplicación ya no la lee ni la escribe.
        /// </summary>
        public bool EsAlerta { get; set; }

        /// <summary>Última vez que se editó el texto o el tipo. Null si nunca se editó.</summary>
        public DateTime? FechaModificacion { get; set; }

        public Cliente? Cliente { get; set; }
    }
}
