using LumaFlow.Effects;

public static class AudioDynamicsTests
{
    public static void Run(Action<bool,string> check)
    {
        var dynamics=new AudioBandDynamics(24);
        var steady=Enumerable.Repeat(.2f,24).ToArray();
        for(var i=0;i<250;i++)dynamics.Update(steady,.02f);
        check(dynamics.Changes.All(v=>v<.001f),"Steady frequency bands settle rather than flashing with unrelated bands");
        var bass=steady.ToArray();bass[1]=.4f;dynamics.Update(bass,.02f);
        check(dynamics.Changes[1]>.8f&&dynamics.Changes[20]<.001f,"Bass-to-bass variation reacts independently of unchanged treble");
        for(var i=0;i<250;i++)dynamics.Update(bass,.02f);
        var treble=bass.ToArray();treble[20]=.24f;dynamics.Update(treble,.02f);
        check(dynamics.Changes[20]>.15f&&dynamics.Changes[1]<.001f,"A quieter treble change remains visible beside steady loud bass");
        var falling=treble.ToArray();falling[20]=.12f;dynamics.Update(falling,.02f);
        check(dynamics.Changes[20]>.3f,"Changes inside a frequency band include decreases as well as increases");
        for(var i=0;i<250;i++)dynamics.Update(new float[24],.02f);
        check(dynamics.Changes.All(v=>v<.001f),"Frequency change accents decay after audio stops");
        var invalid=Enumerable.Repeat(float.NaN,24).ToArray();dynamics.Update(invalid,.02f);
        check(dynamics.Changes.All(float.IsFinite),"Invalid audio samples cannot propagate non-finite changes");

        foreach(var count in new[]{1,8,24,300})
        {
            var(devices,points,input)=PerformanceChecks.Fixture(count);
            var layer=new EffectLayer("frequency-test","spectrum",Color:"#ffffff",Color2:"#ffffff",Space:"path",AudioResponse:"changes");
            var renderer=new SceneRenderer(new("Frequency coverage",[layer]),points,devices);
            var allCovered=true;
            foreach(var bin in Enumerable.Range(0,24))
            {
                var changes=new float[24];changes[bin]=.5f;
                var frame=renderer.Render(0,input with{Level=0,Beat=0,Bands=new float[24],BandChanges=changes},100)["fixture"];
                allCovered &= frame.Any(c=>c!=0);
            }
            check(allCovered,$"Every frequency bin reaches an LED with {count} mapped LEDs");
        }
        var(ds,ps,original)=PerformanceChecks.Fixture(8);
        var changeOnly=new EffectLayer("isolated","spectrum",Color:"#ffffff",Color2:"#ffffff",Space:"path",AudioResponse:"changes");
        var isolated=new SceneRenderer(new("Isolated bands",[changeOnly]),ps,ds);
        var lowChanges=new float[24];lowChanges[0]=.2f;
        var highChanges=new float[24];highChanges[^1]=.2f;
        var lowFrame=isolated.Render(0,original with{Bands=new float[24],BandChanges=lowChanges},100)["fixture"].ToArray();
        var highFrame=isolated.Render(0,original with{Bands=new float[24],BandChanges=highChanges},100)["fixture"];
        check(lowFrame[0]!=0&&lowFrame[^1]==0&&highFrame[0]==0&&highFrame[^1]!=0,"Bass and treble changes light their own frequency regions instead of pulsing every LED");
        var(singleDevice,singlePoint,singleInput)=PerformanceChecks.Fixture(1);
        var quietLow=new float[24];quietLow[0]=.05f;
        var lowGain=new SceneRenderer(new("Quiet bass",[changeOnly with{BassGain=.1f}]),singlePoint,singleDevice);
        var highGain=new SceneRenderer(new("Louder bass",[changeOnly with{BassGain=2}]),singlePoint,singleDevice);
        check(lowGain.Render(0,singleInput with{Bands=new float[24],BandChanges=quietLow},100)["fixture"][0]!=highGain.Render(0,singleInput with{Bands=new float[24],BandChanges=quietLow},100)["fixture"][0],"Per-frequency gain also applies correctly to a single-LED device");
        var mutedBass=new SceneRenderer(new("Muted bass",[changeOnly with{BassGain=0}]),singlePoint,singleDevice);
        check(mutedBass.Render(0,singleInput with{Bands=new float[24],BandChanges=quietLow},100)["fixture"][0]==0,"A zero band gain can mute bass without muting other frequency regions");
        foreach(var invalidLayer in new[]{changeOnly with{BassGain=-1},changeOnly with{TrebleGain=float.NaN},changeOnly with{AudioResponse="invalid"}}){
            var rejected=false;try{StudioRules.Validate(new SceneConfig("Invalid frequency controls",[invalidLayer]));}catch(ArgumentException){rejected=true;}
            check(rejected,"Invalid frequency response settings are rejected");
        }
    }
}
