using LumaFlow;
using LumaFlow.NativeRgb;
using LumaFlow.Effects;

if(args.Length==4&&args[0]=="--network-profile"){PerformanceChecks.NetworkProfile(args[1],args[2],args[3]);return;}
if(args.Length==2&&args[0]=="--profile"){PerformanceChecks.Profile(args[1]);return;}
if(args.Contains("--native-layout")){NativeLayoutTests.Run();return;}
uint RenderOne(Lighting value){var(ds,ps,input)=PerformanceChecks.Fixture(1);return EffectFields.Render(EffectFields.Legacy(value),ps,ds,0,input with{Level=0},value.Brightness)["fixture"][0];}
int passed = 0;
void Check(bool condition, string name) { if (!condition) throw new Exception("FAIL: " + name); Console.WriteLine("PASS: " + name); passed++; }
void Reject(Action action,string name) { bool rejected=false;try{action();}catch(ArgumentException){rejected=true;}Check(rejected,name); }
var rule = new FanRule("curve", "cpu", 60, [new(30,35),new(50,55),new(80,100)]);
Curve.Validate(rule);
Check(Curve.Target(rule,null)==100,"Missing sensor forces full fan output");
Check(Curve.Target(rule,float.NaN)==100,"Invalid sensor forces full fan output");
Check(Curve.Target(rule,85)==100,"Critical temperature overrides a curve");
Check(Curve.Target(rule with {Mode="manual",Speed=35},90)==100,"Critical temperature overrides manual speed");
Check(Curve.Target(rule,40)==45,"Temperature interpolation produces the required fan output");
Check(Curve.Target(rule with {Minimum=50},20)==50,"Fan output respects its minimum");
Curve.Validate(rule with {Speed=0,Minimum=0});
Check(Curve.Target(rule with{Mode="manual",Speed=0,Minimum=0},40)==0,"Case fan fixed output can be zero");
Reject(()=>Curve.Validate(rule with {Critical=120}),"Unsafe critical threshold rejected");
Reject(()=>Curve.Validate(rule with {Points=[new(50,60),new(40,80)]}),"Unsorted temperature points rejected");
Reject(()=>Curve.Validate(rule with {Points=[new(30,60),new(60,50)]}),"Decreasing curve rejected");
Reject(()=>Curve.Validate(rule with {Minimum=float.NaN}),"NaN fan minimum rejected");
foreach(float unsafeTarget in new[]{-1f,199f,6001f,float.NaN,float.PositiveInfinity})Reject(()=>Curve.Validate(rule with{Mode="rpm",TargetRpm=unsafeTarget}),"Unsafe RPM target rejected: "+unsafeTarget);
var rpmRule=rule with{Mode="rpm",TargetRpm=1200,Minimum=30};
Curve.Validate(rpmRule);
Check(Curve.RpmTarget(rpmRule,null,1000,30)==100&&Curve.RpmTarget(rpmRule,90,1000,30)==100,"RPM control fails to full output on missing or critical temperature");
Check(Curve.RpmTarget(rpmRule,40,null,30)==100&&Curve.RpmTarget(rpmRule,40,0,30)==100&&Curve.RpmTarget(rpmRule,40,float.NaN,30)==100,"RPM feedback loss or stall immediately requests full output");
Check(Curve.RpmTarget(rpmRule,40,3000,30)==30&&Curve.RpmTarget(rpmRule,40,200,100)==100,"RPM controller cannot command zero or exceed full output");
Check(Curve.RpmTarget(rpmRule,40,1200,29)==30,"RPM deadband still enforces the protected minimum");
float simulatedDuty=100,simulatedRpm=2000;
for(int tick=0;tick<120;tick++){simulatedDuty=Curve.RpmTarget(rpmRule,40,simulatedRpm,simulatedDuty);simulatedRpm=.7f*simulatedRpm+.3f*simulatedDuty*20;}
Check(Math.Abs(simulatedRpm-1200)<50&&simulatedDuty>=30,"RPM feedback simulation converges without crossing the safe output floor");
var tachReadings=new[]{new SensorReading("/board/fan/0","CPU fan","Board","SuperIO","Fan",800,500,2000),new SensorReading("/other/fan/0","Other fan","Other","SuperIO","Fan",1000,500,2000)};
Check(HardwareService.MatchFeedback("/board/control/0",null,tachReadings)?.Id=="/board/fan/0","RPM feedback pairs matching reported controller channels");
Check(HardwareService.MatchFeedback("/board/control/0","/other/fan/0",tachReadings) is null&&HardwareService.MatchFeedback("unknown",null,tachReadings) is null,"RPM feedback rejects another controller and unknown identifiers");
Check(HardwareService.MatchFeedback("/board/control/0","/board/fan/1",tachReadings.Append(tachReadings[0] with{Id="/board/fan/1"}).ToArray()) is null,"RPM control cannot accidentally use another header tachometer");
var emptyTach=tachReadings[0] with{Value=0,Max=0};
Check(!FanMetadata.Present("/board/control/0",emptyTach,null),"Unused zero-only headers are hidden from Overview");
Check(FanMetadata.Present("/board/control/0",emptyTach with{Max=1200},null),"A previously spinning fan remains visible when it stalls");
Check(FanMetadata.Present("/board/control/0",emptyTach,"cpu"),"An identified CPU fan is never hidden just because its tachometer is zero");
Check(FanMetadata.Present("/gpu-amd/0/control/0",emptyTach,null),"Known GPU fans remain visible during firmware fan-stop");
Check(!FanMetadata.Present("/board/control/0",null,null),"Unmatched connectors are not advertised as attached fans");
Check(FanMetadata.Role("Fan #1","/board/control/0",null)=="unknown","Generic fan numbers do not guess CPU versus case");
Check(FanMetadata.Role("CPU Fan","/board/control/0",null)=="cpu"&&FanMetadata.Role("Chassis Fan","/board/control/1",null)=="case","Hardware CPU and case labels are classified");
Check(FanMetadata.Role("Fan #1","/board/control/0","cpu")=="cpu","Explicit CPU identity survives generic hardware naming");
Reject(()=>FanMetadata.ValidateRole("invalid"),"Invalid fan roles are rejected");
var savedRoles=System.Text.Json.JsonSerializer.Deserialize<Settings>(System.Text.Json.JsonSerializer.Serialize(new Settings{FanRoles=new(){{"/board/control/1","cpu"},{"/board/control/0","case"}}}))!;
Check(savedRoles.FanRoles["/board/control/1"]=="cpu"&&savedRoles.FanRoles["/board/control/0"]=="case","CPU and case roles persist in shared PC settings without changing fan rules");
var stopped=rule with{Mode="rpm",Minimum=0,TargetRpm=0};Curve.Validate(stopped);
Check(Curve.RpmTarget(stopped,40,0,40)==0&&Curve.RpmTarget(stopped,40,null,40)==0,"Intentional zero RPM stays stopped instead of triggering stall recovery");
Check(Curve.RpmTarget(stopped,90,0,0)==100&&Curve.RpmTarget(stopped,null,0,0)==100,"Critical or missing temperature still overrides intentional fan-stop");
var zeroCurve=rule with{Minimum=0,Points=[new(30,0),new(80,100)]};Curve.Validate(zeroCurve);
Check(Curve.Target(zeroCurve,20)==0,"Case fan curve can include fan-stop");
Check(Curve.Target(FanMetadata.Protect(zeroCurve,"cpu"),20)==15,"CPU curve is clamped to precisely 15 percent");
Check(Curve.Target(FanMetadata.Protect(rule with{Mode="manual",Speed=0,Minimum=0},"cpu"),40)==15,"CPU fixed output cannot accidentally stop the fan");
Reject(()=>FanMetadata.Protect(stopped,"cpu"),"CPU zero RPM target rejected by backend protection");
Check(FanMetadata.Protect(stopped,"case").Minimum==0&&FanMetadata.Protect(stopped,"gpu").Minimum==0,"Case and GPU fans have no imposed software floor");
Check(FanMetadata.Minimum("cpu")==15&&FanMetadata.Minimum("case")==0&&FanMetadata.Minimum("gpu",20)==20,"Role limits retain actual hardware constraints");
var migration=new Settings{FanRoles=new(){{"cpu","cpu"},{"case","case"}},FanPresets=new(){{"cpu",rule with{Minimum=35}},{"case",rule with{Minimum=35}}}};
Check(FanMetadata.MigrateMinimums(migration)&&migration.FanPresets["cpu"].Minimum==35&&migration.FanPresets["case"].Minimum==35,"Public upgrades preserve intentional user minima and curves");
Check(!FanMetadata.MigrateMinimums(migration)&&migration.FanPresets["case"].Points==rule.Points,"Minimum migration runs once and retains curve points");
SensorReading Temp(string id,string type,string name,float? value)=>new(type.StartsWith("Gpu")?"/"+(id=="second-gpu"?"gpu-b":"gpu-a")+"/0/temperature/"+id:id,name,type,type,"Temperature",value,value,value);
var chartFixture=new[]{Temp("cpu","Cpu","Core",55),Temp("gpu","GpuAmd","GPU Core",45),Temp("hot","GpuAmd","GPU Hot Spot",75),Temp("vram","GpuAmd","GPU Memory",65),Temp("ram1","Memory","DIMM #1",35),Temp("ram2","Memory","DIMM #3",37),Temp("ram-limit","Memory","Thermal Sensor High Limit",85),Temp("ram-resolution","Memory","Temperature Sensor Resolution",.25f),Temp("ssd","Storage","Composite Temperature",40),Temp("ssd-critical","Storage","Critical Temperature",84),Temp("vrm","SuperIO","VRM",50),Temp("board","SuperIO","Temperature #1",30)};
var chartPoint=ThermalHistory.Capture(DateTimeOffset.UtcNow,chartFixture);
Check(chartPoint.Cpu==55&&chartPoint.Gpu==45&&chartPoint.Hotspot==75&&chartPoint.Vram==65,"GPU core, hotspot and VRAM histories stay independent");
Check(ThermalHistory.GpuCore(chartFixture)?.Id.EndsWith("/gpu")==true&&ThermalHistory.GpuCore(chartFixture)?.Value==45,"GPU tile selects core despite hotter hotspot and VRAM");
Check(ThermalHistory.GpuCore(chartFixture.Where(s=>!s.Id.EndsWith("/gpu"))) is null,"GPU tile never substitutes hotspot when core is missing");
Check(ThermalHistory.GpuCore(chartFixture.Append(Temp("second-gpu","GpuNvidia","GPU Core",48)))?.Id.EndsWith("/second-gpu")==true,"Multiple GPUs select the hottest valid core and its matching device");
Check(chartPoint.Components!.Count==5&&chartPoint.Components["ram1"]==35&&chartPoint.Components["ram2"]==37,"Component history retains individual DIMMs, SSD and board readings");
Check(!chartPoint.Components!.ContainsKey("ram-limit")&&!chartPoint.Components.ContainsKey("ssd-critical")&&!chartPoint.Components.ContainsKey("ram-resolution"),"Temperature limits and sensor resolution are not plotted as live temperatures");
Check(ThermalHistory.Group(chartFixture[^2])=="vrm"&&ThermalHistory.Group(chartFixture[^1])=="board","Generic motherboard sensors never guess VRM identity");
Check(ThermalHistory.Capture(null,[]).Cpu is null&&ThermalHistory.Capture(null,[]).Vram is null,"Missing temperature channels remain unavailable rather than zero");
Check(ThermalHistory.Capture(null,[Temp("gpu","GpuAmd","GPU Core",null)]).Gpu is null,"Lost GPU reading creates a history gap");
Check(RenderOne(new("static","#ff0000",100))==255,"Native RGB frame uses packed RGB color order");
Check(RenderOne(new("static","#ffffff",0))==0,"Zero brightness produces black");
Check(RenderOne(new("audio","#ffffff",100))==0,"Silent audio produces black");

using var asusTransport=new AsusFixture();
using var asus=new AsusAuraDevice(0,"asus-test","test-path","ASUS test",asusTransport,[12,12,8]);
Check(asus.Info.Leds==32&&asus.Info.ZoneDetails.Select(z=>z.Offset).SequenceEqual([0,12,24]),"Native ASUS configuration yields independent 12/12/8 LED zones");
Check(asusTransport.Writes.Count==0,"ASUS discovery does not change lighting modes or colors");
Check(asus.Info.ZoneDetails.All(z=>z.CountSource=="configured"),"ASUS saved lengths are configuration, not hardware detection");
using(var blankTransport=new AsusFixture())using(var blank=new AsusAuraDevice(0,"blank","blank","Blank",blankTransport,null)){
 Check(blank.Info.Leds==0&&blank.Info.ZoneDetails.All(z=>z.CountSource=="unknown"),"New ASUS headers require configuration without invented lengths");
 blank.Configure([8,12,8]);var before=blank.Info.ZoneDetails;
 blank.Configure([5,20,0]);var after=blank.Info.ZoneDetails;
 var moved=LedFrame.RemapOverrides(before,after,new Dictionary<int,string>{{0,"#000001"},{7,"#000002"},{8,"#000003"},{19,"#000004"},{20,"#000005"}});
 Check(moved.Count==3&&moved[0]=="#000001"&&moved[5]=="#000003"&&moved[16]=="#000004","Header resizing preserves local LED overrides on other headers and drops removed addresses");
 Check(after.Select(z=>z.Offset).SequenceEqual([0,5,25]),"Header offsets recompute after arbitrary length changes");
}
asus.BeginDirect();
Check(asusTransport.Writes.Count==4&&asusTransport.Writes[0][1]==0x52&&asusTransport.Writes.Skip(1).All(p=>p[1]==0x35&&p[5]==0xFF),"ASUS direct mode initializes all configured channels without flash writes");
asusTransport.Writes.Clear();
var colors=Enumerable.Range(0,32).Select(i=>(uint)(i+1)).ToArray();asus.WriteColors(colors);
Check(asusTransport.Writes.Count==3&&asusTransport.Writes.Select(p=>p[2]).SequenceEqual(new byte[]{0x80,0x81,0x82}),"ASUS emits separate packets for all three physical headers");
Check(asusTransport.Writes[1][5]==13&&asusTransport.Writes[2][5]==25,"LED data keeps the correct zone offsets");
var packets=AsusAuraDevice.ColorPackets(2,new uint[500]).ToArray();
Check(packets.Length==25&&packets.All(p=>p.Length==65)&&packets.All(p=>p[4]==20),"ASUS splits a 500-LED chain into bounded HID reports");
Check(packets[13][2]==0x12&&packets[13][3]==4&&packets[^1][2]==0x92,"ASUS handles offsets beyond 255 and applies the final packet");
Reject(()=>asus.Configure([12,501,8]),"Oversized ASUS header rejected");
Reject(()=>asus.Configure([12,12]),"Mismatched ASUS zone count rejected");
Reject(()=>asus.WriteColors([1,2]),"Incorrect native LED frame length rejected");

using var mouseTransport=new MouseFixture();
using var mouse=new LogitechG502Device(1,"mouse-test","test-mouse","G502",mouseTransport);
Check(mouse.Info.Leds==2&&mouse.Info.ZoneDetails[1].Name=="Logo","Logitech feature discovery maps primary and logo zones");
Check(mouseTransport.Requests.All(p=>p[3] is 0x0A or 0x1A or 0x2A),"Logitech discovery only issues feature/zone/effect queries");
mouse.BeginDirect();
Check(mouseTransport.Requests[^1][3]==0x8A&&mouseTransport.Requests[^1][4]==1&&mouseTransport.Requests[^1][5]==1,"Logitech direct mode disables persistent flash writes");
mouse.WriteColors([0x332211,0x665544]);
var last=mouseTransport.Requests.TakeLast(2).ToArray();
Check(last[0][4]==0&&last[1][4]==1&&last[0][6]==0x11&&last[0][7]==0x22&&last[1][8]==0x66,"Logitech colors route to distinct zones with correct byte order");
Check(last.All(p=>p[3]==0x3A&&p[5]==1),"Logitech selects the discovered static effect index");
var scene=new uint[]{1,2,3};var overlay=LedFrame.ApplyOverrides(scene,new Dictionary<int,string>{{1,"#ff0000"}},50);
Check(overlay.SequenceEqual(new uint[]{1,127,3})&&scene[1]==2,"Individual LED override affects only its selected LED and follows brightness");
Check(LedFrame.ApplyOverrides(scene,null,50).SequenceEqual(scene),"Clearing LED overrides returns the underlying scene");
Reject(()=>LightingService.ValidateSelection(asus.Info,[-1]),"Negative LED selection rejected");
Reject(()=>LightingService.ValidateSelection(asus.Info,[32]),"LED selection beyond the configured header rejected");
Reject(()=>LightingService.ValidateSelection(asus.Info,[1,1]),"Duplicate LED selection rejected");
Reject(()=>LightingService.ValidateSelection(asus.Info,[]),"Empty LED selection rejected");
RefactorTests.Run(Check);
IdlePerformanceTests.Run(Check);
AudioDynamicsTests.Run(Check);
StudioTests.Run(Check);
EfficiencyTests.Run(Check);
var golden=System.Text.Json.JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"effects-golden.json")))!;
foreach(var result in PerformanceChecks.Golden())Check(golden[result.Key]==result.Value,"Optimized renderer preserves exact pixels: "+result.Key);
{
    // Studio apply must be atomic: a rejected request keeps the previous mapping and live state.
    var atomicDirectory = Path.Combine(Path.GetTempPath(), "LumaFlow-atomic-" + Guid.NewGuid().ToString("N"));
    try
    {
        var atomicSettings = Settings.Load(atomicDirectory);
        using var atomicHardware = new HardwareService(new Settings());
        using var atomicLighting = new LightingService(atomicSettings, atomicHardware);
        var atomicScene = EffectFields.Presets[0].Scene;
        var piece = new MapGroup("a", "Strip", "fixture");
        bool rejected = false;
        try { atomicLighting.ApplyStudio(new(atomicScene, true, 60, 40, new LayoutConfig([piece]))).GetAwaiter().GetResult(); } catch (ArgumentException) { rejected = true; }
        Check(rejected && atomicLighting.Layout.Groups.Length == 0 && Settings.Load(atomicDirectory).Layout.Groups.Length == 0 && !atomicLighting.Current.Enabled, "Rejected studio apply does not half-save its mapping");
        var (fixtureDevices, _, _) = PerformanceChecks.Fixture(8);
        typeof(LightingService).GetField("deviceSnapshot", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(atomicLighting, fixtureDevices);
        rejected = false;
        try { atomicLighting.ApplyStudio(new(atomicScene, false, 60, 40, new LayoutConfig([piece, piece with { Id = "b" }]))).GetAwaiter().GetResult(); } catch (ArgumentException) { rejected = true; }
        Check(rejected && atomicLighting.Layout.Groups.Length == 0, "Overlapping studio mapping is rejected before anything is committed");
        atomicLighting.ApplyStudio(new(atomicScene, false, 35, 40, new LayoutConfig([piece])), keepTargets: false, targetKeys: ["fixture"]).GetAwaiter().GetResult();
        var reloaded = Settings.Load(atomicDirectory);
        Check(atomicLighting.Layout.Groups.Length == 1 && reloaded.Layout.Groups.Length == 1 && reloaded.SelectedRgbKeys is ["fixture"] && atomicLighting.SelectedKeys is ["fixture"], "Studio apply commits mapping, scene and stable target keys together");
    }
    finally { try { Directory.Delete(atomicDirectory, true); } catch { } }
}
Console.WriteLine($"{passed} checks passed. No real hardware was written.");

sealed class AsusFixture : IHidTransport {
 public List<byte[]> Writes {get;}=[];
 public void Write(byte[] p)=>Writes.Add(p.ToArray());
 public byte[] Exchange(byte[] p,Func<byte[],bool> match,int timeoutMs=1200){var r=new byte[65];r[0]=0xEC;r[1]=p[1]==0x82?(byte)2:(byte)0x30;if(p[1]==0xB0)r[6]=3;if(!match(r))throw new Exception("ASUS response did not match");return r;}
 public void Dispose(){}
}
sealed class MouseFixture : IHidTransport {
 public List<byte[]> Requests {get;}=[];
 public void Write(byte[] p)=>Requests.Add(p.ToArray());
 public byte[] Exchange(byte[] p,Func<byte[],bool> match,int timeoutMs=1200){Requests.Add(p.ToArray());var r=new byte[20];p.CopyTo(r,0);if(p[2]==0)r[4]=0x0E;else if(p[3]==0x0A)r[4]=2;else if(p[3]==0x1A){r[4]=p[4];r[6]=(byte)(p[4]+1);r[7]=3;}else if(p[3]==0x2A){r[6]=0;r[7]=p[5]==1?(byte)1:(byte)0;}if(!match(r))throw new Exception("Logitech response did not match");return r;}
 public void Dispose(){}
}





