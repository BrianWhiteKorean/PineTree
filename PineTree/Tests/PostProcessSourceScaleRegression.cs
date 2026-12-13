using System;
using System.Collections;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

internal static class PostProcessSourceScaleRegression
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static object Field(object target, string name) { return target.GetType().GetField(name, Private).GetValue(target); }
    private static object Get(object target, string name) { return target.GetType().GetProperty(name).GetValue(target, null); }
    private static void Set(object target, string name, object value) { target.GetType().GetProperty(name).SetValue(target, value, null); }
    private static object Call(object target, string method, params object[] args) { return target.GetType().GetMethod(method, Private).Invoke(target, args); }

    private static void Expect(object expected, object actual, string description)
    {
        if (!Equals(expected, actual))
            throw new InvalidOperationException(description + ": expected " + expected + ", got " + actual);
    }

    private static void CheckNumber(Form dialog, string name, decimal expected)
    {
        Expect(expected, Convert.ToDecimal(Get(Field(dialog, name), "Value")), dialog.GetType().Name + "." + name);
    }

    private static void CheckHoleDialogs(Form parent, decimal divisor)
    {
        decimal offset = 20m / divisor;
        for (int type = 0; type < 3; type++)
        {
            Set(Field(parent, "cbDeployType"), "SelectedIndex", type);
            Exception error = null;
            bool opened = false;
            using (var timer = new Timer { Interval = 30 })
            {
                timer.Tick += delegate
                {
                    Form child = parent.OwnedForms.Length == 0 ? Form.ActiveForm : parent.OwnedForms[0];
                    if (child == null || child == parent || !child.GetType().Name.StartsWith("Dlg타공_")) return;
                    timer.Stop();
                    opened = true;
                    try
                    {
                        if (type == 0)
                        {
                            foreach (var side in new[] { "Top", "Bottom", "Left", "Right" })
                                CheckNumber(child, "tb" + side, offset);
                        }
                        else
                        {
                            string[] sides = type == 1 ? new[] { "Top", "Bottom" } : new[] { "Left", "Right" };
                            foreach (var side in sides)
                            {
                                for (int position = 1; position <= 6; position++)
                                    CheckNumber(child, "tb" + side + "Pos" + position, offset);
                                CheckNumber(child, "tb" + side + "Gap", 0m);
                            }
                            Set(Field(child, "chk" + sides[0] + "Hole"), "Checked", true);
                        }
                    }
                    catch (Exception ex)
                    {
                        error = ex;
                        child.Close();
                        return;
                    }
                    ((IButtonControl)Field(child, "btnOK")).PerformClick();
                };
                timer.Start();
                Call(parent, "AddPlacement");
            }
            if (error != null) throw error;
            Expect(true, opened, "Hole dialog opened");
        }

        var placements = (IList)Field(parent, "_placements");
        Expect(3, placements.Count, "Saved hole placements");
        Expect(20d, Get(Get(placements[0], "Edges"), "TopMm"), "Finished corner offset");
        Expect(20d, Get(Get(placements[1], "TopRun"), "EndRightMm"), "Finished top run end");
        Expect(20d, Get(Get(placements[2], "LeftRun"), "EndBottomMm"), "Finished left run end");
    }

    private static void CheckSewDialog(Form dialog, decimal divisor, string field, decimal first, decimal second, int index)
    {
        CheckNumber(dialog, field, first / divisor);
        Set(Field(dialog, "cbType"), "SelectedIndex", index);
        CheckNumber(dialog, field, second / divisor);
    }

    private static void CheckPoleSew(UserControl editor, Form dialog, decimal divisor)
    {
        var inputs = new[] { "tbTop", "tbBottom", "tbLeft", "tbRight", "chkCutLine" };
        var enabledInputs = new[] {
            new[] { "tbLeft", "tbRight" }, new[] { "tbTop", "tbBottom" },
            new[] { "tbTop" }, new[] { "tbBottom" }, new[] { "tbLeft", "tbRight", "chkCutLine" }
        };
        for (int type = 0; type < enabledInputs.Length; type++)
        {
            Set(Field(dialog, "cbType"), "SelectedIndex", type);
            foreach (string input in inputs)
                Expect(Array.IndexOf(enabledInputs[type], input) >= 0, Get(Field(dialog, input), "Enabled"), input);
            Expect(type == 4, Get(Field(dialog, "c1ColorPicker2"), "Enabled"), "Slit color picker availability");
            string field = type == 0 || type == 4 ? "tbLeft" : type == 3 ? "tbBottom" : "tbTop";
            CheckNumber(dialog, field, (type <= 1 ? 100m : type == 4 ? 80m : 0m) / divisor);
        }

        Expect(true, Get(Field(dialog, "chkCutLine"), "Checked"), "New round pole defaults to checked");
        Set(Field(dialog, "chkCutLine"), "Checked", false);
        Expect(true, Get(Field(dialog, "c1ColorPicker2"), "Enabled"), "Round pole can preselect a slit color");
        Set(Field(dialog, "chkCutLine"), "Checked", true);
        Set(Field(dialog, "chkDesignLine"), "Checked", true);
        Set(Field(dialog, "tbLeft"), "Value", 25m / divisor);
        Set(Field(dialog, "tbRight"), "Value", 45m / divisor);
        var picker = (Control)Field(dialog, "c1ColorPicker1");
        Set(picker, "Color", Color.FromArgb(12, 34, 56));
        Set(Field(dialog, "c1ColorPicker2"), "Color", Color.FromArgb(78, 90, 123));
        dialog.ShowInTaskbar = false;
        dialog.StartPosition = FormStartPosition.Manual;
        dialog.Left = -4000;
        dialog.Show();
        Application.DoEvents();
        Expect(picker, picker.Parent.GetChildAtPoint(new Point(picker.Left+picker.Width/2, picker.Top+picker.Height/2)),
            "Pole color picker is in front of the input panel");
        Expect(25m / divisor, decimal.Parse((string)Get(Field(dialog, "tbLeft"), "Text")), "Displayed left offset");
        Expect(45m / divisor, decimal.Parse((string)Get(Field(dialog, "tbRight"), "Text")), "Displayed right offset");
        ((IButtonControl)Field(dialog, "btnOK")).PerformClick();
        var setting = Get(dialog, "Setting");
        Call(editor, "CommitPostProcess", -1, setting);
        try
        {
            var poles = (IList)Get(Call(editor, "ReadPdfGenerationSettings"), "PoleSewPasses");
            Expect(1, poles.Count, "PDF pole count");
            Expect(25d, Get(poles[0], "LeftMm"), "PDF left offset");
            Expect(45d, Get(poles[0], "RightMm"), "PDF right offset");
            Expect(null, Get(poles[0], "TopMm"), "PDF omits the top edge");
            Expect(null, Get(poles[0], "BottomMm"), "PDF omits the bottom edge");
            Expect("#0C2238", Get(poles[0], "LineColor"), "PDF pole color");
            Expect("#4E5A7B", Get(poles[0], "SlitColor"), "PDF slit color");
            Expect(true, Get(poles[0], "MakeDesignLine"), "PDF design line enabled");
            var saved = (IList)Field(editor, "_postProcesses");
            using (var reopened = (Form)Call(editor, "CreatePostProcessDialog", saved[0]))
            {
                CheckNumber(reopened, "tbLeft", 25m / divisor);
                CheckNumber(reopened, "tbRight", 45m / divisor);
                Expect(true, Get(Field(reopened, "chkCutLine"), "Checked"), "Reopened round pole slit");
                Expect(true, Get(Field(reopened, "chkDesignLine"), "Checked"), "Reopened pole design line");
                Expect(Color.FromArgb(78, 90, 123).ToArgb(),
                    ((Color)Get(Field(reopened, "c1ColorPicker2"), "Color")).ToArgb(), "Restored slit color");
                Expect(Color.FromArgb(12, 34, 56).ToArgb(),
                    ((Color)Get(Field(reopened, "c1ColorPicker1"), "Color")).ToArgb(), "Restored pole color");
            }
        }
        finally
        {
            Call(editor, "RemovePostProcess", 0);
        }
    }

    private static void CheckBandSew(UserControl editor, Form dialog, decimal divisor)
    {
        CheckSewDialog(dialog, divisor, "tbLineWidth", 30m, 40m, 1);
        var picker = (Control)Field(dialog, "c1ColorPicker1");
        Expect(Color.Black.ToArgb(), ((Color)Get(picker, "Color")).ToArgb(), "Default band color");
        Set(picker, "Color", Color.FromArgb(12, 34, 56));
        dialog.ShowInTaskbar = false;
        dialog.StartPosition = FormStartPosition.Manual;
        dialog.Left = -4000;
        dialog.Show();
        Application.DoEvents();
        Expect(true, picker.Visible, "Band color picker is visible");
        Expect(picker, picker.Parent.GetChildAtPoint(new Point(picker.Left+picker.Width/2, picker.Top+picker.Height/2)),
            "Band color picker is in front of the input panel");
        ((IButtonControl)Field(dialog, "btnOK")).PerformClick();
        var setting = Get(dialog, "Setting");
        Expect(40m, Get(Get(setting, "Parameters"), "DimensionMm"), "Saved finished band margin");
        Call(editor, "CommitPostProcess", -1, setting);
        try
        {
            var bands = (IList)Get(Call(editor, "ReadPdfGenerationSettings"), "BandSewPasses");
            Expect(1, bands.Count, "PDF band count");
            Expect(40d, Get(bands[0], "MarginMm"), "PDF band margin");
            Expect("#0C2238", Get(bands[0], "LineColor"), "PDF band color");
            using (var reopened = (Form)Call(editor, "CreatePostProcessDialog", setting))
            {
                CheckNumber(reopened, "tbLineWidth", 40m / divisor);
                Expect(Color.FromArgb(12, 34, 56).ToArgb(),
                    ((Color)Get(Field(reopened, "c1ColorPicker1"), "Color")).ToArgb(), "Restored band color");
            }
        }
        finally
        {
            Call(editor, "RemovePostProcess", 0);
        }
    }

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            Application.EnableVisualStyles();
            var app = Assembly.LoadFrom(Path.GetFullPath(args[0]));
            var settingType = app.GetType("PineTree.Classes.OrderPostProcessSetting", true);
            bool bandOnly = args.Length > 1 && args[1] == "--band-only";
            bool poleOnly = args.Length > 1 && args[1] == "--pole-only";
            foreach (string editorName in new[] { "UcOrder수성_그룹A", "UcOrder수성_그룹B", "UcOrder라텍스_그룹A" })
            using (var editor = (UserControl)Activator.CreateInstance(app.GetType("PineTree.UserControlsOrder." + editorName, true)))
            {
                editor.GetType().GetField("_sourceWidthMm", Private).SetValue(editor, 500m);
                editor.GetType().GetField("_sourceHeightMm", Private).SetValue(editor, 300m);
                Set(Field(editor, "tbTargetWidth"), "Value", 500m);
                Set(Field(editor, "tbTargetHeight"), "Value", 300m);
                foreach (decimal divisor in new[] { 1m, 10m })
                {
                    var option = Field(editor, divisor == 1m ? "inputOption6" : "inputOption7");
                    Set(Field(editor, "cbZoomType"), "SelectedOption", option);
                    Expect(divisor == 1m ? "1:1" : "1/10", Get(option, "Text"), editorName);
                    foreach (string code in new[] { "HOLE", "WOOD", "WOOD_TB", "POLE_SEW", "HEM_SEW", "BAND_SEW", "ROPE_SEW", "CUT", "AL_SCROLL" })
                    {
                        if (bandOnly && code != "BAND_SEW") continue;
                        if (poleOnly && code != "POLE_SEW") continue;
                        if (code == "AL_SCROLL" && editorName != "UcOrder수성_그룹B") continue;
                        var setting = code == "HOLE"
                            ? app.GetType("PineTree.UserControlsOrder.Dlg후가공공통_타공마크", true)
                                .GetMethod("CreateEmptySetting", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null)
                            : code == "CUT"
                            ? app.GetType("PineTree.UserControlsOrder.Dlg후가공공통_재단선", true)
                                .GetMethod("CreateDefaultSetting", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null)
                            : settingType.GetMethod("Create").Invoke(null, new object[] { code });
                        using (var dialog = (Form)Call(editor, "CreatePostProcessDialog", setting))
                        {
                            switch (code)
                            {
                                case "HOLE": CheckHoleDialogs(dialog, divisor); break;
                                case "WOOD":
                                case "WOOD_TB": CheckNumber(dialog, "tbExtraLine", 80m / divisor); break;
                                case "POLE_SEW": CheckPoleSew(editor, dialog, divisor); break;
                                case "HEM_SEW": CheckSewDialog(dialog, divisor, "tbLength", 15m, 30m, 1); break;
                                case "BAND_SEW": CheckBandSew(editor, dialog, divisor); break;
                                case "ROPE_SEW": CheckSewDialog(dialog, divisor, "tbTop", 30m, 40m, 1); break;
                                case "CUT": CheckNumber(dialog, "tbLineWidth", .6m / divisor); break;
                                case "AL_SCROLL": CheckNumber(dialog, "tbTop", 5m / divisor); break;
                            }
                        }
                    }
                }
            }
            Console.WriteLine(poleOnly ? "PASS: pole sew controls, scale, and color in all three order editors."
                : bandOnly ? "PASS: band sew scale and color in all three order editors."
                : "PASS: source scale reaches all finishing dialogs in all three order editors.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }
}
