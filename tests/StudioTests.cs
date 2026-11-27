using LumaFlow.Effects;
using LumaFlow.NativeRgb;
using System.Numerics;

static class StudioTests
{
 public static void Run(Action<bool,string> check)
 {
  RgbDevice Device(int n,string key="dynamic")=>new(0,key,"Fixture","Test",n,["Header"],[],true,[new(0,"Header",n,0,true)],"");
  var mapping=new LayoutConfig([new("strip","Growing strip","dynamic",Width:1)]);
  var input=new InputFrame(0,[],0,null,45);
  foreach(int count in new[]{0,1,32,33,300,1500}) {
   var d=Device(count);var points=LedMapping.Resolve(mapping,[d]);
   check(points.Length==count&&points.Select(p=>p.Led).Distinct().Count()==count,$"Mapping covers {count} LEDs without fixed sizing");
   foreach(var preset in EffectFields.Presets){var output=EffectFields.Render(preset.Scene,points,[d],2,input,60);check(output[d.Key].Length==count,$"{preset.Name} renders {count} LEDs");}
  }
  check(LedMapping.Resolve(mapping,[Device(40),Device(7,"new-device")]).Length==47,"New device automatically receives mapping");
  var fixedMap=new LayoutConfig([new("part","Fixed range","dynamic",Start:2,Count:3)]);
  var fixedPoints=LedMapping.Resolve(fixedMap,[Device(10)]);
  check(fixedPoints.Count(p=>p.GroupId=="part")==3&&fixedPoints.Length==10,"Partial pieces preserve fallback positions for uncovered LEDs");
  var ring=new MapGroup("ring","Ring","dynamic",Shape:"ring",Width:.8f,Height:.8f);
  var fan=ring with{Shape="fan"};
  check(LedMapping.Position(fan with{Height=.1f},3,12)==LedMapping.Position(fan,3,12),"Legacy stretched fan maps become circular from one diameter");
  check(LedMapping.Position(ring with{Height=.1f},3,12)==LedMapping.Position(ring,3,12),"Ring dots and segments share circular geometry");
  StudioRules.Validate(new LayoutConfig([fan]));
  foreach(int n in new[]{1,8,12,32,500}) {
   var fanPoints=LedMapping.Resolve(new([fan]),[Device(n)]);
   check(fanPoints.Length==n&&Enumerable.Range(0,n).All(i=>LedMapping.Position(fan,i,n)==LedMapping.Position(ring,i,n)),$"Static fan preserves all {n} addresses on the ring");
  }
  check(LedMapping.Position(fan with{Reverse=true,Rotation=90},0,12)==LedMapping.Position(ring with{Reverse=true,Rotation=90},0,12),"Static fan supports wiring reversal and fixed rotation");
  check(LedMapping.Position(ring,0,12)!=LedMapping.Position(ring,11,12),"Ring avoids duplicate endpoint");
  check(LedMapping.Position(ring with{Reverse=true},0,12)==LedMapping.Position(ring,11,12),"Reverse maps physical order independently of effect");
  var grid=ring with{Shape="grid",Columns=3,Serpentine=true};
  check(LedMapping.Position(grid,3,6).X>LedMapping.Position(grid,5,6).X,"Serpentine grid reverses alternate rows");
  var frame=new ScreenFrame(2,1,[new(1,0,0),new(0,0,1)],DateTime.UtcNow);
  check(frame.Sample(0,0)==new Vector3(1,0,0)&&frame.Sample(1,0)==new Vector3(0,0,1),"Screen ambience retains distinct spatial colors");
  check(Vector3.Distance(frame.Sample(.5f,0),new(.5f,0,.5f))<.001f,"Screen sampling interpolates colors");
  var screen=EffectFields.Presets.Single(p=>p.Id=="screen").Scene;
  var rendered=EffectFields.Render(screen,LedMapping.Resolve(mapping,[Device(2)]),[Device(2)],0,input with{Screen=frame},100)["dynamic"];
  check(rendered[0]==255&&rendered[1]==0xff0000,"Mapped screen output sends different colors to different LEDs");
  var mask=new SceneConfig("Masked",[new("base","static",Color:"#ff0000"),new("mask","static",Color:"#0000ff",GroupId:"part")]);
  var colors=EffectFields.Render(mask,fixedPoints,[Device(10)],0,input,100)["dynamic"];
  check(colors[0]==255&&colors[2]==0xff0000&&colors[5]==255,"Layer group masks isolate selected ranges");
  check(EffectFields.Blend(new(.5f,0,0),new(0,.5f,0),100,"add")==new Vector3(.5f,.5f,0),"Add blend composes colors");
  foreach(var p in EffectFields.Presets)StudioRules.Validate(p.Scene);
  check(true,"All shipped presets pass validation");
  bool rejected=false;try{LedMapping.CheckOverlap(new([new("a","A","dynamic"),new("b","B","dynamic")]),[Device(40)]);}catch(ArgumentException){rejected=true;}check(rejected,"Overlapping LED ranges rejected");
  rejected=false;try{StudioRules.Validate(mapping with{Groups=[mapping.Groups[0] with{X=float.NaN}]});}catch(ArgumentException){rejected=true;}check(rejected,"Nonfinite layout rejected");
  rejected=false;try{StudioRules.Validate(screen with{Region=new(.8f,0,.5f,1)});}catch(ArgumentException){rejected=true;}check(rejected,"Out of bounds screen crop rejected");
  var samples=Enumerable.Range(0,1024).Select(i=>(float)Math.Sin(2*Math.PI*1000*i/48000)).ToArray();
  var bands=AudioSpectrum.Analyze(samples,48000);var silence=AudioSpectrum.Analyze(new float[1024],48000);
  check(bands.Max()>.1f&&silence.All(v=>v==0),"FFT detects audio signal and preserves silence");
 }
}
