using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using System.Collections;
internal static class BannerCutRegression
{
    const BindingFlags F=BindingFlags.Instance|BindingFlags.NonPublic;
    static int checks;
    static object Field(object o,string n){return o.GetType().GetField(n,F).GetValue(o);}
    static object Get(object o,string n){return o.GetType().GetProperty(n).GetValue(o,null);}
    static void Set(object o,string n,object v){o.GetType().GetProperty(n).SetValue(o,v,null);}
    static object Call(object o,string n,params object[] a){return o.GetType().GetMethod(n,F).Invoke(o,a);}
    static void Check(bool pass,string message){if(!pass)throw new Exception(message);checks++;}
    [STAThread] static int Main(string[] args)
    {
        try {
            var app=Assembly.LoadFrom(Path.GetFullPath(args[0]));
            var dialogType=app.GetType("PineTree.UserControlsOrder.Dlg후가공공통_재단선",true);
            var setting=dialogType.GetMethod("CreateDefaultSetting",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);
            using(var editor=(UserControl)Activator.CreateInstance(app.GetType("PineTree.UserControlsOrder.UcOrder수성_그룹A",true))) {
                using(var dialog=(Form)Call(editor,"CreatePostProcessDialog",setting)) {
                    Check(dialog.GetType().Name=="Dlg후가공공통_재단선","banner factory opens shared cut dialog");
                    foreach(var name in new[]{"tbTop","tbBottom","tbLeft","tbRight"})
                        Check(Convert.ToDecimal(Get(Field(dialog,name),"Value"))==0m,"default 0mm: "+name);
                    Check(Convert.ToDecimal(Get(Field(dialog,"tbAll"),"Value"))==0m,"all defaults to zero");
                    Check(!(bool)Get(Field(dialog,"chkImageBorder"),"Checked"),"image border defaults to unchecked");
                    Set(Field(dialog,"tbAll"),"Value",-4m);
                    Check(Convert.ToDecimal(Get(Field(dialog,"tbTop"),"Value"))==0m,"unchecked all does not apply");
                    Set(Field(dialog,"chkAll"),"Checked",true);
                    foreach(var name in new[]{"tbTop","tbBottom","tbLeft","tbRight"})
                        Check(Convert.ToDecimal(Get(Field(dialog,name),"Value"))==-4m,"checking all applies negative value: "+name);
                    Set(Field(dialog,"tbAll"),"Value",-2m);
                    foreach(var name in new[]{"tbTop","tbBottom","tbLeft","tbRight"})
                        Check(Convert.ToDecimal(Get(Field(dialog,name),"Value"))==-2m,"checked all follows value: "+name);
                    Set(Field(dialog,"tbTop"),"Value",-3m);Set(Field(dialog,"tbBottom"),"Value",5m);
                    Set(Field(dialog,"tbLeft"),"Value",7m);Set(Field(dialog,"tbRight"),"Value",11m);
                    Check((decimal)Get(Field(dialog,"tbLineWidth"),"Value")==.6m
                        && !(bool)Get(Field(dialog,"tbLineWidth"),"ReadOnly"),"1:1 displays an editable .6mm default");
                    Set(Field(dialog,"tbLineWidth"),"Value",.45m);
                    Set(Field(dialog,"chkImageBorder"),"Checked",true);
                    dialog.StartPosition=FormStartPosition.Manual;dialog.Left=-4000;dialog.Top=-4000;dialog.ShowInTaskbar=false;dialog.Show();Application.DoEvents();
                    ((IButtonControl)Field(dialog,"btnOK")).PerformClick();
                    setting=Get(dialog,"Setting");Check(setting!=null,"OK returns setting");
                }
                Call(editor,"CommitPostProcess",-1,setting);
                var state=editor.GetType().GetMethod("CaptureEditorState").Invoke(editor,null);
                var json=(string)state.GetType().GetMethod("ToJson").Invoke(state,null);
                var restored=state.GetType().GetMethod("FromJson").Invoke(null,new object[]{json});
                using(var other=(UserControl)Activator.CreateInstance(editor.GetType())) {
                    other.GetType().GetMethod("RestoreEditorState").Invoke(other,new object[]{restored});
                    var list=(IList)Field(other,"_postProcesses");Check(list.Count==1,"JSON restores one cut");
                    using(var dialog=(Form)Call(other,"CreatePostProcessDialog",list[0])) {
                        foreach(var pair in new[]{new object[]{"tbTop",-3m},new object[]{"tbBottom",5m},new object[]{"tbLeft",7m},new object[]{"tbRight",11m},new object[]{"tbLineWidth",.45m}})
                            Check(Convert.ToDecimal(Get(Field(dialog,(string)pair[0]),"Value"))==(decimal)pair[1],"dialog restores "+pair[0]);
                        Check((bool)Get(Field(dialog,"chkImageBorder"),"Checked"),"dialog restores the saved image border choice");
                        ((IButtonControl)Field(dialog,"btnCancel")).PerformClick();
                        Check(Get(dialog,"Setting")==null,"cancel returns no changes");
                    }
                    Set(Field(other,"tbTargetWidth"),"Value",724m);Set(Field(other,"tbTargetHeight"),"Value",2154m);
                    var pdf=Call(other,"ReadPdfGenerationSettings");
                    Check((bool)Get(pdf,"MakeCutline"),"cut enabled");
                    foreach(var pair in new[]{new object[]{"CutInsetTopMm",-3d},new object[]{"CutInsetBottomMm",5d},new object[]{"CutInsetLeftMm",7d},new object[]{"CutInsetRightMm",11d},new object[]{"LineWidthMm",.45d}})
                        Check(Convert.ToDouble(Get(pdf,(string)pair[0]))==(double)pair[1],"PDF receives "+pair[0]);
                    Check((double)Get(pdf,"EdgeTopMm")==0 && (double)Get(pdf,"TargetWidthMm")==724,"no page expansion or target resize");
                    Check((bool)Get(pdf,"CutlineFromImage") && !(bool)Get(pdf,"CutInsetsFromPage"),"banner margins use artwork edges");
                    Check(!(bool)Get(pdf,"ShowImageBorder"),"no duplicate image boundary stroke");
                    Check((bool)Get(pdf,"DrawOffsetCutline"),"checked design line draws the signed offset path");
                    pdf.GetType().GetMethod("Validate").Invoke(pdf,null);
                    other.GetType().GetField("_sourceWidthMm",F).SetValue(other,100m);
                    other.GetType().GetField("_sourceHeightMm",F).SetValue(other,80m);
                    Set(Field(other,"tbTargetWidth"),"Value",100m);Set(Field(other,"tbTargetHeight"),"Value",80m);
                    foreach(var mode in new[]{"inputOption6","inputOption7"}) {
                        Set(Field(other,"cbZoomType"),"SelectedOption",Field(other,mode));
                        Check((decimal)Get(other,"WidthMm")==100 && (decimal)Get(other,"HeightMm")==80,"order dimensions stay fixed");
                        var scaled=Call(other,"ReadPdfGenerationSettings");
                        Check((double)Get(scaled,"LineWidthMm")==.45 && (double)Get(scaled,"CutInsetLeftMm")==7 && (double)Get(scaled,"CutInsetBottomMm")==5,"physical thickness and insets independent of scale");
                        Check((double)Get(scaled,"TargetWidthMm")== (mode=="inputOption6"?100:1000),"artwork size follows selected scale");
                    }
                    using(var dialog=(Form)Call(other,"CreatePostProcessDialog",list[0])) {
                        Check((decimal)Get(Field(dialog,"tbLineWidth"),"Value")==.045m,"reopened 1/10 dialog displays the scaled custom thickness");
                        Set(Field(dialog,"tbLineWidth"),"Value",.08m);
                        dialog.StartPosition=FormStartPosition.Manual;dialog.Left=-4000;dialog.Top=-4000;dialog.ShowInTaskbar=false;dialog.Show();Application.DoEvents();
                        ((IButtonControl)Field(dialog,"btnOK")).PerformClick();
                        Call(other,"CommitPostProcess",0,Get(dialog,"Setting"));
                    }
                    Check((double)Get(Call(other,"ReadPdfGenerationSettings"),"LineWidthMm")==.8d,"1/10 input .08mm reaches the engine as .8mm before RIP scaling");
                    Set(pdf,"CutInsetLeftMm",-736d);
                    bool invalid=false;try{pdf.GetType().GetMethod("Validate").Invoke(pdf,null);}catch(TargetInvocationException ex){invalid=ex.InnerException is ArgumentException;}
                    Check(invalid,"C# rejects excessive inset");
                    var grid=Field(other,"FGrid1");var indexer=grid.GetType().GetProperty("Item",new[]{typeof(int),typeof(string)});
                    var summary=(string)indexer.GetValue(grid,new object[]{1,"Summary"});Check(summary.Contains("상 -3")&&summary.Contains("우 11"),"grid includes insets");
                    var parameters=Get(list[0],"Parameters");
                    foreach(var side in new[]{"Top","Bottom","Left","Right"})
                        Set(parameters,"CutInset"+side+"Mm",0m);
                    Check(!(bool)Get(Call(other,"ReadPdfGenerationSettings"),"ShowImageBorder"),"zero offsets never add a duplicate boundary");
                    Set(parameters,"ShowImageBorder",false);
                    Check(!(bool)Get(Call(other,"ReadPdfGenerationSettings"),"MakeCutline"),"unchecked border and all zero skips cutting");
                }
            }
            foreach(var name in new[]{"UcOrder수성_그룹A","UcOrder수성_그룹B","UcOrder라텍스_그룹A"})
                using(var editor=(UserControl)Activator.CreateInstance(app.GetType("PineTree.UserControlsOrder."+name,true))) {
                    var cut=dialogType.GetMethod("CreateDefaultSetting",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);
                    Set(Get(cut,"Parameters"),"CutInsetTopMm",5m);
                    Set(Get(cut,"Parameters"),"ShowImageBorder",true);
                    Call(editor,"CommitPostProcess",-1,cut);
                    var pdf=Call(editor,"ReadPdfGenerationSettings");
                    Check((bool)Get(pdf,"DrawOffsetCutline") && !(bool)Get(pdf,"ShowImageBorder") && (double)Get(pdf,"CutInsetTopMm")==5d,"signed cut retains margins without boundary stroke: "+name);
                }
            Console.WriteLine("PASS "+checks+" banner cutting UI/state/settings checks");return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
