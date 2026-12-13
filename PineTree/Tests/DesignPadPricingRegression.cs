using System;
using System.IO;
using System.Data;
using System.Collections;
using System.Reflection;
using System.Runtime.Serialization;
using System.Windows.Forms;
internal static class DesignPadPricingRegression {
 const BindingFlags F=BindingFlags.Instance|BindingFlags.NonPublic;static int checks;
 static object Field(object o,string n){return o.GetType().GetField(n,F).GetValue(o);}
 static object Get(object o,string n){return o.GetType().GetProperty(n).GetValue(o,null);}
 static void Set(object o,string n,object v){o.GetType().GetProperty(n).SetValue(o,v,null);}
 static object Call(object o,string n,params object[] a){return o.GetType().GetMethod(n,F).Invoke(o,a);}
 static decimal Number(object o,string n){return Convert.ToDecimal(Get(Field(o,n),"Value"));}
 static void Check(bool b,string m){if(!b)throw new Exception(m);checks++;}
 static DataTable Rates(){var t=new DataTable();t.Columns.Add("CustCode");t.Columns.Add("CurrentUnitPrice",typeof(decimal));return t;}
 [STAThread]static int Main(string[] args){try{
  Application.EnableVisualStyles();var app=Assembly.LoadFrom(Path.GetFullPath(args[0]));var type=app.GetType(args.Length > 1 ? args[1] : "PineTree.UserControls.UcOrderDesignPad",true);
  var pad=(Control)FormatterServices.GetUninitializedObject(type);(type.BaseType==typeof(Form)?typeof(Form):typeof(UserControl)).GetConstructor(Type.EmptyTypes).Invoke(pad,new object[0]);
  using(pad){Call(pad,"InitializeComponent");Call(pad,"InitializeOrderPricing");Call(pad,"InitOrderItemTable");Call(pad,"InitOrderEditor");
   var categories=new DataTable();categories.Columns.Add("CategoryName");categories.Rows.Add("현수막");Call(pad,"BindProductCombo",Field(pad,"cbCategoryName"),categories,"CategoryName");Call(pad,"UpdateSelectedOrderEditor");
   var editor=(UserControl)Field(pad,"m_orderEditor");Check(editor!=null,"material editor activated");Check(editor.GetType().GetField("inputNumericBox4",F)==null,"removed quantity control is absent");
   var pageType=app.GetType("PineTree.Classes.OrderSourcePage",true);var page=Activator.CreateInstance(pageType,true);pageType.GetField("SourceWidthMm").SetValue(page,1800d);pageType.GetField("SourceHeightMm").SetValue(page,1200d);Call(editor,"ApplySourceMeasurements",page);
   Check(Number(pad,"tbArea")==2.16m && Number(editor,"inputNumericBox3")==2.16m,"both area displays show one item only");
   Check(Number(pad,"tbQty")==1,"quantity defaults to one");
   var rates=Rates();rates.Rows.Add(DBNull.Value,4000m);rates.Rows.Add("C1",5000m);rates.Rows.Add("OTHER",9999m);
   Call(pad,"ApplyProductPriceCandidates",rates,"C1");Check(Number(pad,"tbUnitPrice")==5000 && Number(pad,"tbAmount")==10800,"dedicated customer rate selected");
   Set(Field(pad,"tbQty"),"Value",3m);
   Check(Number(pad,"tbTotalAmount")==32400,"quantity applied exactly once in footer");
   Check(Number(editor,"inputNumericBox3")==2.16m && Number(pad,"tbArea")==6.48m,"footer area includes quantity while editor area stays per item");
   Check((decimal)Get(editor,"Quantity")==3 && (decimal)Get(editor,"AreaQuantity")==6.48m,"stored total-area contract preserves quantity");
   Check(Number(pad,"tbWorkSum")==0 && Number(pad,"tbAccessory")==0,"undefined costs remain zero");
   Call(pad,"ApplyProductPriceCandidates",rates,"NO_DEDICATED");Check(Number(pad,"tbUnitPrice")==4000 && Number(pad,"tbTotalAmount")==25920,"basic price fallback with same quantity");
   rates.Rows.Add("C1",DBNull.Value);Call(pad,"ApplyProductPriceCandidates",rates,"C1");Check(Number(pad,"tbUnitPrice")==5000,"missing price does not shadow an active dedicated rate");
   rates.Rows.Add("C1",6000m);Call(pad,"ApplyProductPriceCandidates",rates,"C1");Check(Convert.IsDBNull(Get(Field(pad,"tbUnitPrice"),"Value"))&&Convert.IsDBNull(Get(Field(pad,"tbTotalAmount"),"Value")),"ambiguous rates are not silently chosen");
   Call(pad,"ApplyProductPriceCandidates",Rates(),"C1");Check(Convert.IsDBNull(Get(Field(pad,"tbAmount"),"Value")),"missing rate does not show zero as a confirmed price");
   var zero=Rates();zero.Rows.Add(DBNull.Value,0m);Call(pad,"ApplyProductPriceCandidates",zero,"C1");Check(Number(pad,"tbTotalAmount")==0,"explicit zero price is accepted");
   Call(pad,"ApplyProductPriceCandidates",rates,"NO_DEDICATED");Set(Field(editor,"tbTargetWidth"),"Value",1000m);Set(Field(editor,"tbTargetHeight"),"Value",500m);
   Check(Number(pad,"tbArea")==3m && Number(pad,"tbTotalAmount")==12000,"small area applies one-square-metre minimum and quantity");
   Set(Field(pad,"tbQty"),"Value",2.6m);Check(Number(pad,"tbQty")==3,"quantity normalized to a whole count");
   Set(Field(pad,"tbQty"),"Value",-1m);Check(Number(pad,"tbQty")==0 && Number(pad,"tbTotalAmount")==0,"negative quantity normalized to zero");
   Set(Field(pad,"tbQty"),"Value",2m);
   var state=editor.GetType().GetMethod("CaptureEditorState").Invoke(editor,null);Check((decimal)Get(state,"Quantity")==2,"footer quantity captured in editor state");
   using(var restored=(UserControl)Activator.CreateInstance(editor.GetType())){restored.GetType().GetMethod("RestoreEditorState").Invoke(restored,new[]{state});Check((decimal)Get(restored,"Quantity")==2 && Number(restored,"inputNumericBox3")==.5m,"quantity round trip keeps per-item area display");}
   foreach(var n in new[]{"tbArea","tbAmount","tbWorkSum","tbAccessory","tbTotalAmount"})Check((bool)Get(Field(pad,n),"ReadOnly"),"derived footer value is read-only: "+n);
   Set(Field(pad,"tbQty"),"Value",1m);Set(Field(editor,"tbTargetWidth"),"Value",183m);Set(Field(editor,"tbTargetHeight"),"Value",123m);
   
   Check((decimal)Get(editor,"AreaQuantity")==.022509m,"actual small area is preserved for calculation");
   Check(Number(pad,"tbArea")==1m && Number(pad,"tbAmount")==4000m && Number(pad,"tbTotalAmount")==4000m,"customer screenshot case charges selected product one-area price");
   Check((string)Get(Field(pad,"tbArea"),"Text")=="1.00","billable area displays two decimal places");
   Check((string)Get(Field(pad,"tbUnitPrice"),"Text")=="4,000" && (string)Get(Field(pad,"tbAmount"),"Text")=="4,000","unit price and amount display whole currency");
   Set(Field(editor,"tbTargetWidth"),"Value",1000m);Set(Field(editor,"tbTargetHeight"),"Value",1000m);
   Check(Number(pad,"tbAmount")==4000m,"exact one-square-metre boundary uses base charge");
   Set(Field(editor,"tbTargetWidth"),"Value",1010m);Set(Field(pad,"tbQty"),"Value",2m);
   Check(Number(pad,"tbArea")==2.02m && Number(pad,"tbAmount")==4040m && Number(pad,"tbTotalAmount")==8080m,"above threshold uses actual area times selected rate and count");
   Check((string)Get(Field(pad,"tbArea"),"Text")=="2.02" && (string)Get(Field(pad,"tbTotalAmount"),"Text")=="8,080","area and total format after automatic recalculation");
   Set(Field(editor,"tbTargetWidth"),"Value",0m);
   Check(Number(pad,"tbArea")==0m && Number(pad,"tbTotalAmount")==0m,"missing dimensions do not create a minimum charge");
   var screenshotRate=Rates();screenshotRate.Rows.Add(DBNull.Value,10500m);Call(pad,"ApplyProductPriceCandidates",screenshotRate,"");Set(Field(editor,"tbTargetWidth"),"Value",3000m);Set(Field(editor,"tbTargetHeight"),"Value",3500m);Set(Field(pad,"tbQty"),"Value",2m);
   Check(Number(pad,"tbArea")==21m && Number(editor,"inputNumericBox3")==10.5m,"screenshot: footer shows 21 total sqm while editor shows 10.5 per item");
   Check(Number(pad,"tbAmount")==110250m && Number(pad,"tbTotalAmount")==220500m,"screenshot: quantity applied once to final amount");
   Set(Field(pad,"tbQty"),"Value",3m);Check(Number(pad,"tbArea")==31.5m && Number(pad,"tbTotalAmount")==330750m,"quantity change updates total area and amount");
   Set(Field(pad,"tbQty"),"Value",0m);Check(Number(pad,"tbArea")==0m && Number(pad,"tbTotalAmount")==0m,"zero quantity clears total area");
   Check(!(bool)Get(Field(pad,"tbUnitPrice"),"ReadOnly"),"unit price is editable");
   Set(Field(pad,"tbQty"),"Value",2m);Set(Field(pad,"tbUnitPrice"),"Value",5000m);
   Check(Number(pad,"tbAmount")==52500m && Number(pad,"tbTotalAmount")==105000m,"manual price recalculates per-item and final amounts");
   Set(Field(pad,"tbQty"),"Value",3m);Check(Number(pad,"tbUnitPrice")==5000m && Number(pad,"tbTotalAmount")==157500m,"manual price survives quantity changes");
   Set(Field(editor,"tbTargetWidth"),"Value",1000m);Set(Field(editor,"tbTargetHeight"),"Value",500m);Check(Number(pad,"tbUnitPrice")==5000m && Number(pad,"tbTotalAmount")==15000m,"manual price survives dimensions and minimum-area calculation");
   Set(Field(pad,"tbUnitPrice"),"Value",0m);Check(Number(pad,"tbTotalAmount")==0m,"manual zero price accepted");
   Set(Field(pad,"tbUnitPrice"),"Value",DBNull.Value);Check(Convert.IsDBNull(Get(Field(pad,"tbTotalAmount"),"Value")),"blank manual price remains unconfirmed");
   Set(Field(pad,"tbUnitPrice"),"Value",7000m);Check(Number(pad,"tbTotalAmount")==21000m,"manual price can replace a missing catalog rate");
   string manualJson=(string)Call(pad,"CaptureDesignPadState");var manualState=app.GetType("PineTree.Classes.OrderDesignPadState").GetMethod("FromJson").Invoke(null,new object[]{manualJson});Check((decimal?)Get(manualState,"UnitPrice")==7000m,"manual price included in saved snapshot");
   Call(pad,"ApplyProductPriceCandidates",screenshotRate,"");Check(Number(pad,"tbUnitPrice")==10500m,"new catalog selection can replace prior manual price");
   Call(pad,"InvalidateSelectedProductPrice");Check(Convert.IsDBNull(Get(Field(pad,"tbUnitPrice"),"Value")),"selection reset clears previous product price");
   if(type.Name=="UcOrderDesignPad") {
    Check(Number(pad,"tbImageWidth")==1000m && Number(pad,"tbImageHeight")==500m,"footer dimensions follow source dimensions");
    Check(!(bool)Get(Field(pad,"tbImageWidth"),"ReadOnly") && !(bool)Get(Field(pad,"tbImageHeight"),"ReadOnly"),"footer dimensions are editable");
    Set(Field(pad,"tbUnitPrice"),"Value",7000m);
    Set(Field(pad,"tbImageWidth"),"Value",1500m);Set(Field(pad,"tbImageHeight"),"Value",2000m);
    Check(Number(pad,"tbArea")==9m && Number(pad,"tbAmount")==21000m && Number(pad,"tbTotalAmount")==63000m,"manual dimensions drive area and existing pricing formula");
    Set(Field(pad,"tbQty"),"Value",2m);
    Check(Number(pad,"tbImageWidth")==1500m && Number(pad,"tbImageHeight")==2000m && Number(pad,"tbArea")==6m && Number(pad,"tbTotalAmount")==42000m,"quantity changes retain manual sizes and multiply once");
    Set(Field(pad,"tbUnitPrice"),"Value",8000m);
    Check(Number(pad,"tbArea")==6m && Number(pad,"tbTotalAmount")==48000m,"manual unit price retains entered dimensions");
    var accessories=(DataTable)Field(pad,"m_orderItems");var accessory=accessories.NewRow();accessory["TotalAmount"]=1200m;accessories.Rows.Add(accessory);
    Call(pad,"UpdateOrderPriceSummary",false);
    Check(Number(pad,"tbTotalAmount")==49200m && Number(pad,"tbArea")==6m,"accessory total added once using manual dimensions");
    accessories.Rows.Clear();
    Set(Field(pad,"tbImageWidth"),"Value",100m);Set(Field(pad,"tbImageHeight"),"Value",100m);
    Check(Number(pad,"tbArea")==2m && Number(pad,"tbTotalAmount")==16000m,"manual small dimensions preserve one-area minimum per item");
    Set(Field(pad,"tbImageWidth"),"Value",DBNull.Value);
    Check(Number(pad,"tbArea")==0m && Number(pad,"tbTotalAmount")==0m,"blank manual size clears area and base amount");
    Set(Field(pad,"tbImageWidth"),"Value",-1m);
    Check(Number(pad,"tbImageWidth")==0m && Number(pad,"tbArea")==0m,"negative size is normalized");
    Set(Field(editor,"tbTargetWidth"),"Value",3000m);Set(Field(editor,"tbTargetHeight"),"Value",2000m);
    Check(Number(pad,"tbImageWidth")==3000m && Number(pad,"tbImageHeight")==2000m && Number(pad,"tbArea")==12m,"artwork size changes refresh footer dimensions");
    Call(pad,"ResetOrderPricing");
    Check(Number(pad,"tbQty")==1m && Number(pad,"tbImageWidth")==3000m && Number(pad,"tbImageHeight")==2000m,"reset reinitializes image-size synchronization");
    var source=Field(pad,"m_sourceDocument");
    var sourcePages=(IDictionary)Field(source,"_pages");
    pageType.GetField("SourceWidthMm").SetValue(page,3500d);pageType.GetField("SourceHeightMm").SetValue(page,2000d);
    sourcePages[0]=page;
    type.GetField("m_orderEditor",F).SetValue(pad,null);
    Call(pad,"UpdateOrderPriceSummary",false);
    Check(Number(pad,"tbImageWidth")==3500m && Number(pad,"tbImageHeight")==2000m && Number(pad,"tbArea")==7m,"analyzed image dimensions available before selecting an editor");
    Set(Field(pad,"tbImageWidth"),"Value",1000m);
    Set(source,"Revision",(int)Get(source,"Revision")+1);
    Call(pad,"UpdateOrderPriceSummary",false);
    Check(Number(pad,"tbImageWidth")==3500m,"replacement artwork refreshes manually entered sizes even when source dimensions match");
    var nextPage=Activator.CreateInstance(pageType,true);pageType.GetField("SourceWidthMm").SetValue(nextPage,2000d);pageType.GetField("SourceHeightMm").SetValue(nextPage,1000d);sourcePages[1]=nextPage;
    Set(source,"WorkingPage",1);Call(pad,"UpdateOrderPriceSummary",false);
    Check(Number(pad,"tbImageWidth")==2000m && Number(pad,"tbImageHeight")==1000m && Number(pad,"tbArea")==2m,"artboard switch refreshes dimensions");
   }
  }
  Console.WriteLine("PASS: footer pricing / quantity / customer priority / missing rates / zero fees / state: "+checks);return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
