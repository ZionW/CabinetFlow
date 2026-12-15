using Eto.Drawing;
using Eto.Forms;

namespace CabinetFlow;

internal sealed class UiLocale
{
    static readonly string[] Languages = { "繁體中文", "English", "日本語", "한국어" };
    static Rhino.PersistentSettings? Settings => CabinetFlowPlugin.Instance?.Settings;
    static int language = Math.Max(0, Array.IndexOf(Languages, Settings?.GetString("Language", Languages[0])));
    static readonly Dictionary<string,string[]> Entries = ReadEntries();
    readonly HashSet<Control> tracked = new();
    readonly List<Action> updates = new();
    internal bool Updating { get; private set; }

    static Dictionary<string,string[]> ReadEntries()
    {
        using var stream = typeof(UiLocale).Assembly.GetManifestResourceStream("CFStudio.Translations.tsv")!;
        using var reader = new StreamReader(stream);
        var entries = new Dictionary<string,string[]>();
        while (reader.ReadLine() is { } line)
        {
            var cells = line.Split('\t');
            if (cells.Length != 4) continue;
            var key = cells[0].Split('~');
            cells[0] = key[^1];
            entries.Add(key[0], cells);
        }
        return entries;
    }

    internal static string Text(string key) =>
        Entries.TryGetValue(key, out var values) ? values[language] : key;

    internal void Track(Control control)
    {
        if (!tracked.Add(control)) return;
        if (control is DynamicLayout dynamicLayout) dynamicLayout.Create();
        switch(control)
        {
            case Label label when !string.IsNullOrEmpty(label.Text):
                var labelKey = label.Text;
                updates.Add(() => label.Text = Text(labelKey));
                break;
            case CheckBox check:
                var checkKey = check.Text;
                updates.Add(() => check.Text = Text(checkKey));
                break;
            case Button button:
                var buttonKey = button.Text;
                updates.Add(() => button.Text = Text(buttonKey));
                break;
            case TabControl tabs:
                foreach (var page in tabs.Pages)
                {
                    var tabKey = page.Text;
                    updates.Add(() => page.Text = Text(tabKey));
                    if(page.Content != null) Track(page.Content);
                }
                return;
            case DropDown drop when drop.DataStore is string[] options:
                updates.Add(() => {
                    var index = drop.SelectedIndex;
                    drop.DataStore = options.Select(Text).ToArray();
                    drop.SelectedIndex = index;
                });
                break;
        }
        if (control is Container container)
            foreach (var child in container.Controls) Track(child);
    }

    internal Control Toolbar(Window owner, string title, Action? changed = null)
    {
        var select = new DropDown { DataStore = Languages, SelectedIndex = language };
        var help = new Button();
        help.Click += (_, _) => ShowHelp(owner);
        void Apply()
        {
            Updating = true;
            try
            {
                owner.Title = "CFStudio 0.16 | " + Text(title);
                help.Text = Text("操作說明");
                foreach (var update in updates) update();
            }
            finally { Updating = false; }
            changed?.Invoke();
        }
        select.SelectedIndexChanged += (_, _) => {
            if (select.SelectedIndex < 0) return;
            language = select.SelectedIndex;
            Settings?.SetString("Language", Languages[language]);
            Apply();
        };
        Apply();
        var row = new DynamicLayout { Spacing = new Size(6, 4) };
        row.AddSeparateRow(null, select, help);
        return row;
    }

    static void ShowHelp(Window owner)
    {
        var dialog = new Dialog { Title = Text("操作說明"), ClientSize = new Size(540, 340), Padding = 14 };
        var close = new Button { Text = Text("關閉") };
        close.Click += (_, _) => dialog.Close();
        dialog.DefaultButton = close;
        var content = new DynamicLayout { Spacing = new Size(8, 8) };
        for (int i = 1; i <= 5; i++)
            content.AddRow(new Label { Text = Text($"help{i}"), Wrap = WrapMode.Word });
        content.AddRow(null);
        var layout = new DynamicLayout { Spacing = new Size(8, 8) };
        layout.Add(new Scrollable { Content = content }, true, true);
        layout.AddSeparateRow(null, close);
        dialog.Content = layout;
        dialog.ShowModal(owner);
    }
}
