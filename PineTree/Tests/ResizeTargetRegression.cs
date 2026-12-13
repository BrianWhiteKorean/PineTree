using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
class ResizeTargetRegression
{
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static object Get(object o, string n) { return o.GetType().GetProperty(n, F).GetValue(o, null); }
    static object Field(object o, string n) { return o.GetType().GetField(n, F).GetValue(o); }
    static void Set(object o, string n, object v) { o.GetType().GetProperty(n, F).SetValue(o, v, null); }
    static object Call(object o, string n, params object[] a) { try { foreach (var m in o.GetType().GetMethods(F)) if (m.Name == n && m.GetParameters().Length == a.Length) return m.Invoke(o, a); throw new MissingMethodException(n); } catch (TargetInvocationException e) { throw e.InnerException; } }
    static void Check(bool ok, string why) { if (!ok) throw new Exception(why); checks++; }
    static async Task Run(object editor, string folder)
    {
        var source = Get(editor, "SourceDocument");
        await (Task)Call(source, "LoadAsync", Path.Combine(folder, "source.pdf"));
        Check(Get(source, "CurrentPage") != null, "Source analysis: " + Get(source, "FileInfo"));
        var combo = Field(editor, "cbResizeTarget");
        Check((int)Get(combo, "SelectedIndex") == 0, "Default canvas");
        foreach (var edge in new[] { "tbEdgeLeft", "tbEdgeRight", "tbEdgeTop", "tbEdgeBottom" })
            Set(Field(editor, edge), "Value", 5m);
        foreach (int scale in new[] { 1, 10 })
        {
            Set(Field(editor, "cbZoomType"), "SelectedOption", Field(editor, scale == 10 ? "inputOption7" : "inputOption6"));
            foreach (int mode in new[] { 0, 1, 2 })
            {
                Set(combo, "SelectedIndex", mode);
                var settings = Call(editor, "ReadPdfGenerationSettings");
                Check((bool)Get(settings, "StretchImageToTarget") == (mode != 0), "Stretch setting");
                Check(Math.Abs(Convert.ToDouble(Get(settings, "TargetWidthMm")) - (100 * scale + (mode != 0 ? 10 : 0))) < .001, "Target width: " + Get(settings, "TargetWidthMm"));
                Check(Convert.ToDouble(Get(settings, "EdgeLeftMm")) == (mode == 1 ? -5 : mode == 2 ? 0 : 5), "Canvas edge");
                await (Task)Call(editor, "GeneratePdfToPathAsync", Path.Combine(folder, "output-" + scale + "-" + mode + ".pdf"), settings);
            }
        }
        Set(Field(editor, "tbEdgeLeft"), "Value", -3m);
        var state = Call(editor, "CaptureEditorState");
        var json = (string)Call(state, "ToJson");
        state = state.GetType().GetMethod("FromJson").Invoke(null, new object[] { json });
        Check((string)Get(state, "ResizeTarget") == "BOTH" && (decimal)Get(state, "EdgeLeftMm") == -3m, "JSON round trip");
        Set(source, "OutputBusy", true);
        Check(!(bool)Get(combo, "Enabled"), "Disabled during output");
        Set(source, "OutputBusy", false);
        await (Task)Call(source, "SelectPageAsync", 1);
        Check((int)Get(combo, "SelectedIndex") == 0, "New artboard defaults to canvas");
        await (Task)Call(source, "SelectPageAsync", 0);
        Check((int)Get(combo, "SelectedIndex") == 2, "Per-artboard restore");
        using (var restored = (Control)Activator.CreateInstance(editor.GetType()))
        {
            Call(restored, "RestoreEditorState", state);
            await (Task)Call(Get(restored, "SourceDocument"), "EnsureLoadedAsync");
            Check((int)Get(Field(restored, "cbResizeTarget"), "SelectedIndex") == 2, "Order restore");
            Check(Convert.ToDecimal(Get(Field(restored, "tbEdgeLeft"), "Value")) == -3m, "Negative edge restore");
        }
    }
    [STAThread] static int Main(string[] args)
    {
        int exit = 0;
        Application.EnableVisualStyles();
        var app = Assembly.LoadFrom(Path.GetFullPath(args[0]));
        string editorName = args.Length > 2 ? args[2] : "UcOrder수성_그룹A";
        using (var editor = (Control)Activator.CreateInstance(app.GetType("PineTree.UserControlsOrder." + editorName)))
        using (var host = new Form { ClientSize = new Size(450, 900), ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Left = -4000, Top = -4000 })
        {
            host.Controls.Add(editor);
            host.Shown += async delegate { try { await Run(editor, Path.GetFullPath(args[1])); Console.WriteLine("PASS: " + checks + " resize-target UI checks: " + editorName); } catch (Exception e) { Console.Error.WriteLine(e); exit = 1; } finally { host.Close(); } };
            Application.Run(host);
        }
        return exit;
    }
}
