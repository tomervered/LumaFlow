using LumaFlow;
using LumaFlow.Runtime;
using LumaFlow.NativeRgb;
using LumaFlow.Effects;
public static class IdlePerformanceTests
{
    public static void Run(Action<bool,string> check)
    {
        var clock=new Clock();var demand=new RuntimeDemand(clock);
        check(demand.SensorInterval(false).TotalSeconds==15,"No viewer and no fan control reduce sensor polling to fifteen seconds");
        demand.TouchViewer();check(demand.SensorInterval(false).TotalSeconds==1,"Opening a client wakes one-second monitoring");
        clock.Now+=TimeSpan.FromSeconds(13).Ticks;check(demand.SensorInterval(false).TotalSeconds==15,"Expired viewer demand returns to idle polling");
        check(demand.SensorInterval(true).TotalSeconds==1,"Active fan regulation never takes the dormant sensor interval");
        demand.ThermalLighting=true;check(demand.SensorInterval(false).TotalSeconds==1,"Thermal lighting retains fresh temperatures without a dashboard");
        var staticScene=new SceneConfig("Solid",[new("solid","static")]);
        check(LightingSchedule.Interval(new(Enabled:false),staticScene,false).TotalSeconds==15,"Paused RGB no longer spins at twenty wakes per second");
        check(LightingSchedule.Interval(new(Enabled:true),staticScene,false).TotalSeconds==15,"Unchanging solid RGB holds its frame while idle");
        check(LightingSchedule.Interval(new(Enabled:true),staticScene,true).TotalMilliseconds==50,"LED identification retains its active update cadence");
        check(LightingSchedule.Interval(new(Enabled:true),EffectFields.Presets.Single(p=>p.Id=="audio").Scene,false).TotalMilliseconds==50,"Live audio effects retain their frame budget");
        var store=new FrameStore();var borrowed=new uint[]{1,2,3};store.Publish("test",borrowed);borrowed[0]=5;
        check(store.NeedsWrite("test",borrowed,false),"Reused render buffers still detect changed USB frames");
        store.Publish("test",borrowed);long before=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<100;i++)store.Publish("test",borrowed);
        check(GC.GetAllocatedBytesForCurrentThread()==before,"Steady frame publication reuses its storage without allocations");
        var analyzer=new SpectrumAnalyzer(48000);var samples=new float[1024];var bands=new float[24];analyzer.Analyze(samples,bands);before=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<20;i++)analyzer.Analyze(samples,bands);
        check(GC.GetAllocatedBytesForCurrentThread()==before,"Steady FFT analysis reuses the complex and output buffers");
        var layer=new EffectLayer("native");var descriptor=System.ComponentModel.TypeDescriptor.GetProperties(layer)["AudioGain"]!;
        check(!descriptor.IsReadOnly,"Native property editor exposes writable audio parameters");
    }
    private sealed class Clock:TimeProvider{public long Now;public override long GetTimestamp()=>Now;public override long TimestampFrequency=>TimeSpan.TicksPerSecond;}
}
