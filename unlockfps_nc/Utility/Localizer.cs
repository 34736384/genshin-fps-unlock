using System.ComponentModel;
using System.Globalization;
using System.Reflection;

namespace unlockfps_nc.Utility
{
    /// <summary>
    /// Localizes a form from its culture specific resx (e.g. MainForm.zh-Hans.resx) for <see cref="CultureInfo.CurrentUICulture"/>
    /// and switches it to the matching Windows UI font. The layout stays in the designer files: the resx files only
    /// hold the translated properties, keyed like the designer would ("Control.Text", "Control.ToolTip", "Combo.Items1", "$this.Text").
    /// </summary>
    internal static class Localizer
    {
        // UI font per script, in order of preference. Cultures that are not listed keep the default (Segoe UI).
        private static readonly (string Culture, string[] Fonts)[] UiFonts =
        [
            ("zh-Hans", ["Microsoft YaHei UI", "Microsoft YaHei"]),
            ("zh-Hant", ["Microsoft JhengHei UI", "Microsoft JhengHei"]),
            ("zh", ["Microsoft YaHei UI", "Microsoft YaHei"]),
            ("ja", ["Yu Gothic UI", "Meiryo UI", "MS UI Gothic"]),
            ("ko", ["Malgun Gothic"]),
        ];


        public static void Apply(Form form)
        {
            var culture = CultureInfo.CurrentUICulture;
            var components = GetComponentFields(form);

            if (GetUiFontFamily(culture) is { } fontFamily)
                ApplyFont(form, components.Select(c => c.Component), fontFamily);

            ApplyResources(form, components, culture);
        }

        public static string? GetUiFontFamily(CultureInfo culture)
        {
            for (var c = culture; !Equals(c, CultureInfo.InvariantCulture); c = c.Parent) {
                foreach (var (name, fonts) in UiFonts) {
                    if (c.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                        return fonts.FirstOrDefault(IsFontInstalled);
                }
            }
            return null;
        }

        // FontFamily.Name is localized ("맑은 고딕" on Korean Windows), so look the family up by its English name instead of comparing names.
        private static bool IsFontInstalled(string fontFamily)
        {
            try {
                using var family = new FontFamily(fontFamily);
                return true;
            }
            catch (ArgumentException) {
                return false;
            }
        }

        private static List<(string Name, IComponent Component)> GetComponentFields(Form form)
        {
            return form.GetType()
                .GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Where(f => typeof(IComponent).IsAssignableFrom(f.FieldType))
                .Select(f => (f.Name, f.GetValue(form) as IComponent))
                .Where(x => x.Item2 != null)
                .Select(x => (x.Name, x.Item2!))
                .ToList();
        }

        private static void ApplyResources(Form form, List<(string Name, IComponent Component)> components, CultureInfo culture)
        {
            var resources = new ComponentResourceManager(form.GetType());
            resources.ApplyResources(form, "$this", culture);

            var toolTips = components.Select(c => c.Component).OfType<ToolTip>().ToList();

            foreach (var (name, component) in components) {
                // simple properties: Text, BalloonTipText, Title, Filter, ...
                resources.ApplyResources(component, name, culture);

                if (component is Control control && toolTips.Count > 0 && resources.GetString($"{name}.ToolTip", culture) is { } toolTipText) {
                    var owner = toolTips.FirstOrDefault(t => !string.IsNullOrEmpty(t.GetToolTip(control))) ?? toolTips[0];
                    owner.SetToolTip(control, toolTipText);
                }

                if (component is ComboBox comboBox)
                    ApplyComboItems(resources, comboBox, name, culture);
            }
        }

        // "Combo.Items", "Combo.Items1", "Combo.Items2", ... like the WinForms designer writes them
        private static void ApplyComboItems(ComponentResourceManager resources, ComboBox comboBox, string name, CultureInfo culture)
        {
            var items = new List<object>();
            for (var i = 0; ; i++) {
                var item = resources.GetString(i == 0 ? $"{name}.Items" : $"{name}.Items{i}", culture);
                if (item == null)
                    break;
                items.Add(item);
            }

            if (items.Count == 0)
                return;

            var selectedIndex = comboBox.SelectedIndex;
            comboBox.BeginUpdate();
            comboBox.Items.Clear();
            comboBox.Items.AddRange(items.ToArray());
            comboBox.EndUpdate();
            if (selectedIndex < comboBox.Items.Count)
                comboBox.SelectedIndex = selectedIndex;
        }

        private static void ApplyFont(Form form, IEnumerable<IComponent> components, string fontFamily)
        {
            // Changing the form font also auto scales the layout (AutoScaleMode.Font) to the new font's metrics.
            form.Font = WithFamily(form.Font, fontFamily);

            // Controls with an explicit font (bold labels, menu strips) don't inherit it from the form.
            foreach (var control in Descendants(form)) {
                if (!control.Font.Name.Equals(fontFamily, StringComparison.OrdinalIgnoreCase))
                    control.Font = WithFamily(control.Font, fontFamily);

                if (control is ToolStrip toolStrip)
                    ApplyFont(toolStrip.Items, fontFamily);
            }

            // Context menus are components, not child controls.
            foreach (var contextMenu in components.OfType<ContextMenuStrip>()) {
                contextMenu.Font = WithFamily(contextMenu.Font, fontFamily);
                ApplyFont(contextMenu.Items, fontFamily);
            }
        }

        private static void ApplyFont(ToolStripItemCollection items, string fontFamily)
        {
            foreach (ToolStripItem item in items) {
                if (item is ToolStripDropDownItem { HasDropDownItems: true } dropDownItem) {
                    dropDownItem.DropDown.Font = WithFamily(dropDownItem.DropDown.Font, fontFamily);
                    ApplyFont(dropDownItem.DropDownItems, fontFamily);
                }
            }
        }

        private static IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control child in parent.Controls) {
                yield return child;
                foreach (var descendant in Descendants(child))
                    yield return descendant;
            }
        }

        private static Font WithFamily(Font font, string fontFamily)
            => new(fontFamily, font.Size, font.Style, font.Unit);
    }
}
