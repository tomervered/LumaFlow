using System.Net;
using System.Text.Json;
using LumaFlow;
using LumaFlow.Configuration;
using LumaFlow.NativeRgb;
using LumaFlow.Security;

public static class RefactorTests
{
    public static void Run(Action<bool, string> check)
    {
        bool Reject(Action action) { try { action(); return false; } catch (ArgumentException) { return true; } }
        var rule = new FanRule("manual", "cpu", 0, [new(30, 0), new(80, 100)]);
        check(Reject(() => Curve.Validate(rule with { Points = [null!, new(80, 100)] })), "Null curve points produce validation errors before hardware access");
        var quietAudio = new LumaFlow.Effects.InputFrame(.02f,new float[24],0,null,null);
        var audioPoint = new LumaFlow.Effects.LedPoint("audio-fixture",0,0,"ring",.5f,.5f,.5f);
        var lowGain = new LumaFlow.Effects.EffectLayer("audio","audio",Color:"#ffffff");
        check(LumaFlow.Effects.EffectFields.Sample(lowGain with{AudioGain=3},audioPoint,0,quietAudio).Length()>LumaFlow.Effects.EffectFields.Sample(lowGain,audioPoint,0,quietAudio).Length(),"Audio sensitivity visibly amplifies quiet input without raising master brightness");
        foreach(var gain in new[]{float.NaN,0f,8.1f})check(Reject(()=>LumaFlow.Effects.StudioRules.Validate(new LumaFlow.Effects.SceneConfig("Invalid audio gain",[lowGain with{AudioGain=gain}]))),"Unsafe audio sensitivity rejected: "+gain);
        check(JsonSerializer.Deserialize<LumaFlow.Effects.EffectLayer>("{\"Id\":\"legacy\",\"Effect\":\"audio\"}")!.AudioGain==1,"Existing scenes retain their original audio response when no sensitivity is saved");
        check(Reject(() => FanMetadata.Protect(rule, "unknown")), "Unidentified headers cannot receive software control");
        check(Reject(() => FanMetadata.Protect(rule, "pump")), "Resolved pump role is enforced at the backend");
        check(FanMetadata.Protect(rule with { Mode = "auto" }, "pump").Mode == "auto", "Firmware restore remains possible for protected roles");
        check(FanMetadata.Role("CPU Fan", "/board/control/0", "case") == "cpu", "Explicit hardware CPU identity cannot be downgraded by a label");
        check(FanMetadata.Role("Pump", "/board/control/0", "case") == "pump", "Explicit hardware pump identity cannot be downgraded by a label");
        check(SensorIdentity.SameController("/gpu/1/temperature/0", "/gpu/1/load/0") && !SensorIdentity.SameController("/gpu/1/temperature/0", "/gpu/2/load/0"), "Sensor identity pairs metrics by device rather than enumeration order");
        check(!ThermalHistory.IsMeasurement(new("metadata","Critical Temperature","Drive","Storage","Temperature",85,85,85)), "Fixed warning limits cannot become fan-control temperature sources");
        var gpuSensors=new[]{new SensorReading("/gpu/1/temperature/0","GPU Core","GPU one","GpuAmd","Temperature",60,60,60),new SensorReading("/gpu/1/temperature/1","GPU Memory","GPU one","GpuAmd","Temperature",70,70,70),new SensorReading("/gpu/2/temperature/0","GPU Core","GPU two","GpuAmd","Temperature",50,50,50),new SensorReading("/gpu/2/temperature/1","GPU Memory","GPU two","GpuAmd","Temperature",95,95,95),new SensorReading("/gpu/1/load/0","GPU Core","GPU one","GpuAmd","Load",80,80,80),new SensorReading("/gpu/2/load/0","GPU Core","GPU two","GpuAmd","Load",5,5,5)};
        var gpuPoint=ThermalHistory.Capture(null,gpuSensors);
        check(gpuPoint.Gpu==60&&gpuPoint.Vram==70,"Multi-GPU VRAM is from the selected core's device rather than the hottest unrelated memory");
        var utilization=JsonSerializer.SerializeToElement(TelemetrySummary.Read(gpuSensors,ThermalHistory.GpuCore(gpuSensors)),new JsonSerializerOptions{PropertyNamingPolicy=JsonNamingPolicy.CamelCase});
        check(utilization.GetProperty("gpuLoad").GetSingle()==80,"GPU load follows the same device as the temperature tile");
        var lower = FanRegulator.Evaluate(rule with { Speed = 0 }, 40, 1000, 1, 0, 100);
        check(lower.Output == 0 && lower.ShouldWrite, "Final duty reduction reaches exact zero inside the normal deadband");
        check(FanRegulator.Evaluate(rule with { Minimum = 15 }, 40, 1000, 15, 15, 100).Output == 15, "Regulator respects CPU floor");
        check(FanRegulator.Evaluate(rule, 90, 1000, 0, 0, 100).Output == 100, "Thermal escalation is immediate");
        check(FanRegulator.Evaluate(rule, 40, 1000, 50, 0, 100).Output == 45, "Duty reductions remain bounded");
        check(Reject(() => FanRegulator.Evaluate(rule, 40, 1000, 30, float.NaN, 100)), "Invalid hardware bounds cannot reach actuator writes");
        check(NativeDeviceIdentity.Key(1, 2, "serial", "port-a") == NativeDeviceIdentity.Key(1, 2, "serial", "port-b"), "Serial-backed RGB identity survives a port move");
        check(NativeDeviceIdentity.Key(1, 2, null, "port-a") != NativeDeviceIdentity.Key(1, 2, null, "port-b"), "Serial-less devices do not invent stable identity");
        check(LocalNetwork.IsPrivate(IPAddress.Parse("192.168.1.1")) && LocalNetwork.IsPrivate(IPAddress.Parse("172.31.0.1")) && !LocalNetwork.IsPrivate(IPAddress.Parse("172.32.0.1")) && !LocalNetwork.IsPrivate(IPAddress.Loopback), "LAN discovery excludes public and loopback addresses");

        var scratch = Path.Combine(Path.GetTempPath(), "LumaFlow-tests-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SettingsStore(scratch);
            var settings = store.Load();
            check(!settings.LanEnabled && settings.Port == 5278, "Fresh installations default to local-only access");
            var options = AppOptions.Resolve(["--port", "5299", "--lan-enabled", "true"], settings);
            check(options.Port == 5299 && options.LanEnabled, "Runtime configuration has one validated port and LAN policy");
            check(Reject(() => AppOptions.Resolve(["--port", "80"], settings)) && Reject(() => AppOptions.Resolve(["--port"], settings)), "Malformed or reserved runtime options fail clearly");
            settings.Save();
            settings.FanRoles["header"] = "cpu";
            settings.Save();
            check(File.Exists(store.FilePath + ".bak") && store.Load().FanRoles["header"] == "cpu", "Settings persist with a known-good backup");
            File.WriteAllText(store.FilePath, "{broken");
            var recovered = store.Load();
            check(recovered.RecoveryWarning.Length > 0 && Directory.GetFiles(scratch, "*.corrupt-*").Length == 1, "Malformed settings recover and preserve damaged input");
            recovered.Save();
            check(store.Load().Token.Length == 64, "Recovered settings remain writable and valid");

            var pairing = new PairingService(recovered);
            var ticket = pairing.Ticket();
            var claim = JsonSerializer.SerializeToElement(pairing.Claim(new(ticket, "Fixture phone")));
            var credential = claim.GetProperty("token").GetString()!;
            var id = claim.GetProperty("id").GetString()!;
            check(pairing.Authorize(credential, false), "Claimed browser receives a working independent credential");
            check(!pairing.Authorize(recovered.Token, false) && pairing.Authorize(recovered.Token, true), "Master bootstrap credential is loopback-only");
            check(Reject(() => pairing.Claim(new(ticket, "Replay"))), "QR pairing tickets cannot be replayed");
            check(!File.ReadAllText(store.FilePath).Contains(credential), "Phone credential is stored hashed rather than in plaintext");
            pairing.Revoke(id);
            check(!pairing.Authorize(credential, false), "Revocation immediately invalidates a paired browser");
            check(Reject(() => pairing.Claim(new(new string('0', 64), "Unknown"))), "Unissued pairing tickets are rejected");
            recovered.FanRoles = null!; recovered.Layout = null!; recovered.Token = "bad";
            SettingsStore.Normalize(recovered);
            check(recovered.FanRoles.Count == 0 && recovered.Layout.Groups.Length == 0 && recovered.Token.Length == 64, "Null collections and invalid credentials normalize to valid settings");
            RunActuatorTests(check, Reject, store.Load());
        }
        finally
        {
            if (!Path.GetFullPath(scratch).StartsWith(Path.GetFullPath(Path.GetTempPath()) + "LumaFlow-tests-", StringComparison.OrdinalIgnoreCase)) throw new Exception("Unexpected scratch path");
            if (Directory.Exists(scratch)) Directory.Delete(scratch, true);
        }
    }

    private static void RunActuatorTests(Action<bool,string> check,Func<Action,bool> reject,Settings settings)
    {
        var cpu=new FixtureFan("/board/control/0");
        var fan=new FixtureFan("/board/control/1");
        float? source=40;
        var control=new FanControlService(settings,_=>source);
        control.Discover([cpu,fan]);
        var zero=new FanRule("manual","cpu",0,[new(30,0),new(80,100)]);
        check(reject(()=>control.Apply(fan.Id,zero,[],true))&&fan.Writes.Count==0,"Unknown fan roles fail before actuator writes");
        control.SetRole(cpu.Id,"cpu");control.SetRole(fan.Id,"case");
        control.Apply(cpu.Id,zero,[],true);control.Apply(fan.Id,zero,[],true);
        check(cpu.Writes[^1]==15&&fan.Writes[^1]==0,"Actuator fixtures enforce CPU 15 percent and intentional case stop");
        var rpm=zero with{Mode="rpm",TargetRpm=1000,RpmSensor="/board/fan/1"};
        check(reject(()=>control.Apply(fan.Id,rpm,[],true)),"Unconfirmed RPM association cannot reach an actuator");
        var readings=new[]{new SensorReading("/board/fan/1","Fan 1","Board","SuperIO","Fan",800,0,1000),new SensorReading("/other/fan/1","Other","Other","SuperIO","Fan",900,0,1000)};
        check(reject(()=>control.ConfirmFeedback(fan.Id,"/other/fan/1",readings)),"Feedback confirmation cannot cross controller boundaries");
        control.ConfirmFeedback(fan.Id,"/board/fan/1",readings);
        control.Apply(fan.Id,rpm,readings,true);
        check(fan.Writes[^1]==100&&control.Readings(readings).Single(f=>f.Id==fan.Id).FeedbackConfirmed,"Confirmed positive RPM target starts with a boost");
        check(reject(()=>control.Apply(fan.Id,rpm with{RpmSensor="/board/fan/0"},readings,true)),"An applied RPM rule must match the confirmed sensor");
        source=null;control.Tick(readings);
        check(cpu.Writes[^1]==100&&fan.Writes[^1]==100,"Lost source temperature forces all active fixture fans to full output");
        source=40;control.SetRole(fan.Id,"pump");
        check(fan.Restores>0&&reject(()=>control.Apply(fan.Id,zero,readings,true)),"Changing to pump releases firmware and blocks direct API-equivalent control");
        control.SetRole(fan.Id,"case");control.Apply(fan.Id,zero with{Speed=40},readings,true);
        cpu.FailWrites=true;control.Tick(readings);
        check(control.Error is not null&&fan.Writes[^1]==95,"One failing actuator does not interrupt regulation of another");
        cpu.FailWrites=false;control.Discover([fan]);
        check(control.Readings(readings).All(f=>f.Id!=cpu.Id)&&cpu.Restores>0,"Removed controls are released and disappear from the current snapshot");
        fan.Minimum=float.NaN;
        check(reject(()=>control.Apply(fan.Id,zero,readings,true)),"Invalid actuator bounds fail before a hardware command");
        fan.Minimum=0;
        check(reject(()=>control.Apply(fan.Id,zero,readings,false)),"Non-admin callers cannot reach fixture software control");
        control.ReleaseAll();
        check(control.Readings(readings).All(f=>f.Rule is null),"Normal release clears active controller rules");
    }

    private sealed class FixtureFan(string id) : IFanActuator
    {
        public string Id=>id;
        public string Name=>"Fan";
        public string Hardware=>"Fixture";
        public float? Value=>Writes.Count==0?null:Writes[^1];
        public float Minimum{get;set;}
        public float Maximum=>100;
        public bool FailWrites{get;set;}
        public int Restores{get;private set;}
        public List<float> Writes{get;}=[];
        public void SetSoftware(float value){if(FailWrites)throw new IOException("Fixture failure");Writes.Add(value);}
        public void RestoreFirmware()=>Restores++;
    }
}
