using System;
using System.IO;
using PdfSharp.Fonts;

namespace BudgetManager
{
    /// <summary>
    /// Resolvedor de fuentes personalizado para PdfSharp 6 en Windows.
    /// Mapea las fuentes estándar (Arial, Georgia, Times New Roman) leyendo los archivos .ttf directamente de la carpeta del sistema.
    /// </summary>
    public class WindowsFontResolver : IFontResolver
    {
        public FontResolverInfo ResolveTypeface(string familyName, bool bold, bool italic)
        {
            string name = familyName.ToLower().Trim();
            
            if (name == "arial")
            {
                if (bold && italic) return new FontResolverInfo("Arial-BoldItalic");
                if (bold) return new FontResolverInfo("Arial-Bold");
                if (italic) return new FontResolverInfo("Arial-Italic");
                return new FontResolverInfo("Arial-Regular");
            }
            if (name == "georgia")
            {
                if (bold && italic) return new FontResolverInfo("Georgia-BoldItalic");
                if (bold) return new FontResolverInfo("Georgia-Bold");
                if (italic) return new FontResolverInfo("Georgia-Italic");
                return new FontResolverInfo("Georgia-Regular");
            }
            if (name == "times new roman" || name == "times")
            {
                if (bold && italic) return new FontResolverInfo("Times-BoldItalic");
                if (bold) return new FontResolverInfo("Times-Bold");
                if (italic) return new FontResolverInfo("Times-Italic");
                return new FontResolverInfo("Times-Regular");
            }
            
            // Fallback por defecto a Arial Regular
            return new FontResolverInfo("Arial-Regular");
        }

        public byte[] GetFont(string faceName)
        {
            string fontPath = "";
            switch (faceName)
            {
                case "Arial-Regular": fontPath = @"C:\Windows\Fonts\arial.ttf"; break;
                case "Arial-Bold": fontPath = @"C:\Windows\Fonts\arialbd.ttf"; break;
                case "Arial-Italic": fontPath = @"C:\Windows\Fonts\ariali.ttf"; break;
                case "Arial-BoldItalic": fontPath = @"C:\Windows\Fonts\arialbi.ttf"; break;

                case "Georgia-Regular": fontPath = @"C:\Windows\Fonts\georgia.ttf"; break;
                case "Georgia-Bold": fontPath = @"C:\Windows\Fonts\georgiab.ttf"; break;
                case "Georgia-Italic": fontPath = @"C:\Windows\Fonts\georgiai.ttf"; break;
                case "Georgia-BoldItalic": fontPath = @"C:\Windows\Fonts\georgiaz.ttf"; break;

                case "Times-Regular": fontPath = @"C:\Windows\Fonts\times.ttf"; break;
                case "Times-Bold": fontPath = @"C:\Windows\Fonts\timesbd.ttf"; break;
                case "Times-Italic": fontPath = @"C:\Windows\Fonts\timesi.ttf"; break;
                case "Times-BoldItalic": fontPath = @"C:\Windows\Fonts\timesbi.ttf"; break;
                
                default: fontPath = @"C:\Windows\Fonts\arial.ttf"; break;
            }

            if (File.Exists(fontPath))
            {
                try
                {
                    return File.ReadAllBytes(fontPath);
                }
                catch
                {
                    // Silenciar errores de lectura/acceso
                }
            }

            // Fallback de seguridad al archivo Arial estándar en Windows
            string fallback = @"C:\Windows\Fonts\arial.ttf";
            if (File.Exists(fallback))
            {
                return File.ReadAllBytes(fallback);
            }

            return null!;
        }
    }
}
