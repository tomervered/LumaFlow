using LumaFlow;
using LumaFlow.Effects;
using System.Reflection;
using System.Text.Json;

static class EfficiencyTests
{
 public static void Run(Action<bool,string> check){
  foreach(var count in new[]{1,8,33,300}){
   var(musicDevices,musicPoints,musicInput)=PerformanceChecks.Fixture(count);
   var musicScene=EffectFields.Presets.Single(p=>p.Id=="music-flow").Scene;
   var musicRenderer=new SceneRenderer(musicScene,musicPoints,musicDevices);
   var silent=musicInput with{Level=0,Beat=0,Bands=new float[24]};
   check(musicRenderer.Render(1,silent,100)["fixture"].All(c=>c==0),$"Music flow is dark in silence at {count} LEDs");
   var firstMusic=musicRenderer.Render(0,musicInput,100)["fixture"].ToArray();
   check(!firstMusic.SequenceEqual(musicRenderer.Render(2.5,musicInput with{Level=.4f,Bands=musicInput.Bands.Reverse().ToArray()},100)["fixture"]),$"Music flow follows changing audio at {count} LEDs without hardware-size assumptions");
   var noBeat=musicRenderer.Render(1,musicInput with{Beat=0},100)["fixture"].ToArray();
   check(!noBeat.SequenceEqual(musicRenderer.Render(1,musicInput with{Beat=1},100)["fixture"]),$"Music flow responds to beat accents at {count} LEDs");
   var low=musicRenderer.Render(1,silent with{Bands=Enumerable.Range(0,24).Select(i=>i<12?.5f:0).ToArray()},100)["fixture"].ToArray();
   check(!low.SequenceEqual(musicRenderer.Render(1,silent with{Bands=Enumerable.Range(0,24).Select(i=>i>=12?.5f:0).ToArray()},100)["fixture"]),$"Music flow distinguishes frequency bands at {count} LEDs");
  }
  var(ds,ps,input)=PerformanceChecks.Fixture(33);var scene=EffectFields.Presets[0].Scene;var renderer=new SceneRenderer(scene,ps,ds);
  var first=renderer.Render(0,input,60);var old=first["fixture"].ToArray();var next=renderer.Render(2,input,60);
  check(ReferenceEquals(first,next)&&ReferenceEquals(first["fixture"],next["fixture"]),"Compiled renderer reuses frame buffers");
  check(!old.SequenceEqual(next["fixture"]),"Reused buffers still animate");
  check(!LumaFlow.NativeRgb.LedFrame.RequiresWrite(false,[1,2],[1,2]),"Identical LED frames skip redundant USB reports");
  check(LumaFlow.NativeRgb.LedFrame.RequiresWrite(true,[1,2],[1,2])&&LumaFlow.NativeRgb.LedFrame.RequiresWrite(false,null,[1,2]),"Mode changes and initial frames force hardware writes");
  check(LumaFlow.NativeRgb.LedFrame.RequiresWrite(false,[1,2],[1,3])&&LumaFlow.NativeRgb.LedFrame.RequiresWrite(false,[1],[1,2]),"Changed colors and LED counts still write");
  long before=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<20;i++)renderer.Render(i,input,60);check(GC.GetAllocatedBytesForCurrentThread()==before,"Compiled renderer allocates zero bytes per steady frame");
  var settings=new Settings();using var hardware=new HardwareService(new Settings());using var lighting=new LightingService(settings,hardware);
  typeof(LightingService).GetField("deviceSnapshot",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(lighting,ds);
  settings.Layout=new([new("migrated","Migrated header","fixture",Shape:"fan",X:.2f,Y:.3f,Width:.14f)]);
  typeof(LightingService).GetMethod("RefreshDeviceBindings",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(lighting,[ds]);
  check(lighting.Layout.Groups.Single().DeviceKey=="fixture"&&lighting.Layout.Groups.Single().Shape=="fan","Discovery refreshes migrated runtime layout instead of retaining stale device bindings");
  var json=new JsonSerializerOptions(JsonSerializerDefaults.Web);var layout=new LayoutConfig([]);
  var full=JsonSerializer.SerializeToElement(lighting.Preview(new(scene,layout,2)),json);
  var compact=JsonSerializer.SerializeToElement(lighting.Preview(new(scene with{Layers=scene.Layers.ToArray()},new([]),2,true)),json);
  check(full.GetProperty("points").EnumerateArray().Select(p=>p.GetProperty("color").GetString()).SequenceEqual(compact.GetProperty("colors").EnumerateArray().Select(p=>p.GetString())),"Compact preview matches full geometry preview");
  check(JsonSerializer.Serialize(compact).Length<JsonSerializer.Serialize(full).Length/3,"Compact preview substantially reduces repeated payload");
  var changed=scene with{Layers=[new("red","static",Color:"#ff0000")]};var red=JsonSerializer.SerializeToElement(lighting.Preview(new(changed,layout,2,true)),json);
  check(red.GetProperty("colors")[0].GetString()=="#ff0000","Preview cache invalidates on scene edits");
  settings.LedOverrides["fixture"]=new(){{0,"#ffffff"}};
  var overridden=JsonSerializer.SerializeToElement(lighting.Preview(new(changed,layout,2,true)),json);
  check(overridden.GetProperty("colors")[0].GetString()=="#ffffff"&&overridden.GetProperty("colors")[1].GetString()=="#ff0000","Preview shows saved LED overrides without changing other LEDs");
  settings.LedOverrides.Clear();
  var sameScene=JsonSerializer.SerializeToElement(lighting.Preview(new(changed,layout,2,true)),json);
  check(sameScene.GetProperty("colors")[0].GetString()=="#ff0000","Preview overrides never replace the renderer borrowed buffers");
  settings.LedOverrides["fixture"]=new(){{0,"#ffffff"}};
  var ignored=JsonSerializer.SerializeToElement(lighting.Preview(new(changed with{HonorOverrides=false},layout,2,true)),json);
  check(ignored.GetProperty("colors")[0].GetString()=="#ff0000","Preview honors the Keep individual LED colors setting");
  settings.LedOverrides.Clear();
  var cleared=JsonSerializer.SerializeToElement(lighting.Preview(new(changed,layout,2,true)),json);
  check(cleared.GetProperty("colors")[0].GetString()=="#ff0000","Clearing overrides restores the preview scene even with cached buffers");
  bool rejected=false;try{lighting.Preview(new(changed with{Gamma=float.NaN},layout));}catch(ArgumentException){rejected=true;}check(rejected,"Preview cache still validates changed inputs");
  var readings=new[]{new SensorReading("cpu","CPU","CPU","Cpu","Temperature",50,40,60),new SensorReading("gpu","GPU","GPU","GpuAmd","Temperature",55,40,60),new SensorReading("ssd","SSD","Disk","Storage","Temperature",45,40,50),new SensorReading("voltage","Vcore","Board","Motherboard","Voltage",1,1,1),new SensorReading("fan","Fan","Board","Motherboard","Fan",700,500,900)};
  typeof(HardwareService).GetField("sensors",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(hardware,readings);
  check(hardware.DashboardSensors(null,false).Length==5&&hardware.DashboardSensors("cooling",true).Length==5,"Full sensor endpoint and expanded view preserve every sensor");
  check(hardware.DashboardSensors("overview",false).Length==3,"Closed sensor panel sends only overview readings");
  check(hardware.DashboardSensors("cooling",false).Any(s=>s.Id=="ssd"),"Collapsed cooling keeps all temperature source choices");
  using(var bitmap=new System.Drawing.Bitmap(2,2,System.Drawing.Imaging.PixelFormat.Format32bppArgb)){bitmap.SetPixel(0,0,System.Drawing.Color.Red);bitmap.SetPixel(1,0,System.Drawing.Color.Lime);bitmap.SetPixel(0,1,System.Drawing.Color.Blue);bitmap.SetPixel(1,1,System.Drawing.Color.White);var pixels=BitmapPixels.Read(bitmap,new byte[16]);check(pixels.SequenceEqual(new[]{System.Numerics.Vector3.UnitX,System.Numerics.Vector3.UnitY,System.Numerics.Vector3.UnitZ,System.Numerics.Vector3.One}),"Bulk bitmap sampling preserves RGB channels and row order");}
  foreach(var brightness in new[]{0f,33f,50f,100f}){bool exact=true;for(int v=0;v<256;v++){var hex=$"#{v:x2}{v:x2}{v:x2}";uint raw=(uint)(v|(v<<8)|(v<<16));var packed=LumaFlow.NativeRgb.LedFrame.ParseColor(hex);exact&=raw==packed;var output=LumaFlow.NativeRgb.LedFrame.ApplyPackedOverrides([0],new Dictionary<int,uint>{{0,packed}},brightness)[0];uint expected=(uint)(byte)(v*brightness/100);expected|=expected<<8|expected<<16;exact&=output==expected;}check(exact,$"Cached overrides preserve all channel values at {brightness}% brightness");}
 }
}
