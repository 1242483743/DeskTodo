using System.Windows.Media;

namespace DesktopTodo
{
    internal static class UiTypography
    {
        internal const double TaskSize = 14;
        internal const double TaskLineHeight = 22;
        internal const double TaskTimeSize = 11;
        internal static readonly FontFamily InterfaceFamily = CreateInterfaceFamily();

        private static FontFamily CreateInterfaceFamily()
        {
            var latin = new FontFamily("Segoe UI");
            var family = new FontFamily { Baseline = latin.Baseline, LineSpacing = latin.LineSpacing };
            // Select the Chinese font directly. A localized Segoe fallback can
            // otherwise substitute a different CJK face before reaching YaHei UI.
            family.FamilyMaps.Add(new FontFamilyMap {
                Unicode = "2E80-2FFF, 3000-303F, 3100-312F, 31A0-31BF, 31C0-31EF, 3400-4DBF, 4E00-9FFF, F900-FAFF, FE30-FE4F, FF00-FFEF, 20000-323AF",
                Target = "Microsoft YaHei UI, Global User Interface"
            });
            family.FamilyMaps.Add(new FontFamilyMap { Unicode = "0000-10FFFF", Target = "Segoe UI, Global User Interface" });
            return family;
        }
    }
}
