using LumaFlow.Effects;
using LumaFlow.NativeRgb;
using System.Diagnostics;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;

static class PerformanceChecks
{
 public static void NetworkProfile(string stateFile,string historyFile,string destination){
  var options=new JsonSerializerOptions(JsonSerializerDefaults.Web);var state=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(stateFile))!.AsObject();
  var sensors=state["sensors"]!.Deserialize<LumaFlow.SensorReading[]>(options)!;using var hardware=new LumaFlow.HardwareService(new LumaFlow.Settings());typeof(LumaFlow.HardwareService).GetField("sensors",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.SetValue(hardware,sensors);
  object Size(string value){var bytes=System.Text.Encoding.UTF8.GetBytes(value);using var stream=new MemoryStream();using(var compressed=new System.IO.Compression.BrotliStream(stream,System.IO.Compression.CompressionLevel.Fastest,true))compressed.Write(bytes);return new{Json=bytes.Length,Brotli=stream.Length};}
  var result=new Dictionary<string,object>{{"FullState",Size(state.ToJsonString())}};
  foreach(var view in new[]{"overview","lighting","cooling"}){var copy=state.DeepClone().AsObject();copy["sensors"]=JsonSerializer.SerializeToNode(hardware.DashboardSensors(view,false),options);result[view]=Size(copy.ToJsonString());}
  var history=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(historyFile))!.AsArray();result["FullHistory"]=Size(history.ToJsonString());result["HistoryDeltaTwoSamples"]=Size(new System.Text.Json.Nodes.JsonArray(history.TakeLast(2).Select(p=>p!.DeepClone()).ToArray()).ToJsonString());
  var(ds,ps,input)=Fixture(33);using var rgb=new LumaFlow.LightingService(new(),hardware);typeof(LumaFlow.LightingService).GetField("deviceSnapshot",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.SetValue(rgb,ds);
  var scene=EffectFields.Presets[0].Scene;result["FullPreview33Leds"]=Size(JsonSerializer.Serialize(rgb.Preview(new(scene,new([]),2)),options));result["CompactPreview33Leds"]=Size(JsonSerializer.Serialize(rgb.Preview(new(scene,new([]),2,true)),options));
  File.WriteAllText(destination,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine("Network profile saved.");
 }
 public static (RgbDevice[],LedPoint[],InputFrame) Fixture(int count){RgbDevice d=new(0,"fixture","Fixture","Test",count,["Header"],[],true,[new(0,"Header",count,0,true)],"");return([d],LedMapping.Resolve(new([]),[d]),new(.2f,Enumerable.Range(0,24).Select(i=>i/24f).ToArray(),.4f,new(2,2,[Vector3.UnitX,Vector3.UnitY,Vector3.UnitZ,Vector3.One],DateTime.UtcNow.AddHours(1)),62));}
 public static Dictionary<string,string> Golden(){var result=new Dictionary<string,string>();foreach(var n in new[]{1,33,300}){var(ds,ps,input)=Fixture(n);foreach(var preset in EffectFields.Presets)foreach(double t in new[]{0d,2.5d}){var colors=EffectFields.Render(preset.Scene,ps,ds,t,input,70)["fixture"];result[$"{n}/{preset.Id}/{t}"]=Convert.ToHexString(SHA256.HashData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(colors.AsSpan())));}}return result;}
 public static void Profile(string destination){var(ds,ps,input)=Fixture(1500);var scene=new SceneConfig("Benchmark",[new("a","rainbow"),new("b","wave",Opacity:35,Blend:"add"),new("c","sparkle",Opacity:40,Blend:"screen"),new("d","comet",Opacity:60,Blend:"add",Space:"path")]);var renderer=new SceneRenderer(scene,ps,ds);for(int i=0;i<50;i++)renderer.Render(i*.05,input,60);long before=GC.GetAllocatedBytesForCurrentThread();var clock=Stopwatch.StartNew();for(int i=0;i<200;i++)renderer.Render(i*.05,input,60);clock.Stop();File.WriteAllText(destination,JsonSerializer.Serialize(new{Frames=200,Leds=1500,Layers=4,ElapsedMs=clock.Elapsed.TotalMilliseconds,AllocatedBytes=GC.GetAllocatedBytesForCurrentThread()-before,Golden=Golden()},new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine($"Benchmark saved: {destination}");}
}

