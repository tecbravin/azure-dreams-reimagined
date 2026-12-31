using UnityEngine;
using UnityEngine.Rendering;

namespace AzureDreamsReimagined
{
    /// <summary>World-space wheel dust: reused emitter, soft overlapping puffs, no FX per frame allocations.</summary>
    public sealed class AuraBikeDust : MonoBehaviour
    {
        private static Material _sharedMaterial;
        private static readonly AnimationCurve SizeCurve = AnimationCurve.EaseInOut(0f, .45f, 1f, 2.8f);
        private static readonly Gradient DustGradient = CreateDustGradient();

        private static Gradient CreateDustGradient()
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(.7f, .58f, .4f), 0f), new GradientColorKey(new Color(.84f, .76f, .6f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.65f, .09f), new GradientAlphaKey(.4f, .5f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        internal static void ReleaseSharedResources()
        {
            if (_sharedMaterial) { Destroy(_sharedMaterial); _sharedMaterial = null; }
        }

        private ParticleSystem _particles;
        private float _remainder;
        public void Initialize()
        {
            if(!_sharedMaterial)
            {
                var shader=Resources.Load<Shader>("Shaders/AuraBikeDust");
                if(!shader) return;
                _sharedMaterial=new Material(shader){name="Aura Bike dense wheel dust",hideFlags=HideFlags.DontSave};
            }
            _particles=gameObject.AddComponent<ParticleSystem>();
            _particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=_particles.main;main.loop=false;main.playOnAwake=false;
            main.cullingMode=ParticleSystemCullingMode.Pause;
            main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=MobileProfile.Active?128:256;
            main.startLifetime=new ParticleSystem.MinMaxCurve(.5f,.95f);
            main.startSize=new ParticleSystem.MinMaxCurve(.24f,.48f);
            main.startSpeed=0f;main.gravityModifier=-.025f;
            var emission=_particles.emission;emission.enabled=false;
            var shape=_particles.shape;shape.enabled=false;
            var size=_particles.sizeOverLifetime;size.enabled=true;
            size.size=new ParticleSystem.MinMaxCurve(1f,SizeCurve);
            var colors=_particles.colorOverLifetime;colors.enabled=true;
            colors.color=new ParticleSystem.MinMaxGradient(DustGradient);
            var renderer=GetComponent<ParticleSystemRenderer>();renderer.renderMode=ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial=_sharedMaterial;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
        }

        internal const float WheelOffset = .6f;

        public void Present(Vector3 feet,Vector2 travel,float intensity,float dt)
        {
            if(!_particles || !TowerGameController.ParticlesEnabled)
            {
                _remainder=0;
                if(_particles && _particles.IsAlive(true)) _particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                return;
            }
            if(intensity<=0f || dt<=0f){_remainder=0;return;}
            intensity=Mathf.Clamp01(intensity);
            var backward=-new Vector3(travel.x,0,travel.y).normalized;
            var side=new Vector3(-backward.z,0,backward.x);
            float rateScale=MobileProfile.Active?.55f:1f;
            _remainder+=Mathf.Lerp(35f,110f,intensity)*rateScale*Mathf.Min(dt,.1f);
            int count=Mathf.Min(8,Mathf.FloorToInt(_remainder));_remainder=Mathf.Max(0f,_remainder-count);
            if(count<=0) return;
            if(!_particles.isPlaying) _particles.Play();
            float sizeScale=Mathf.Lerp(.8f,1.25f,intensity);
            var wheelBase=feet+backward*WheelOffset;
            var p=new ParticleSystem.EmitParams{startColor=Color.white};
            for(int i=0;i<count;i++)
            {
                p.position=wheelBase+side*Random.Range(-.19f,.19f)+Vector3.up*Random.Range(.08f,.18f);
                p.velocity=backward*Random.Range(.5f,1.5f)+side*Random.Range(-.4f,.4f)+Vector3.up*Random.Range(.12f,.5f);
                p.startSize=Random.Range(.28f,.48f)*sizeScale;
                p.startLifetime=Random.Range(.5f,.95f);
                p.rotation=Random.Range(0f,360f);
                _particles.Emit(p,1);
            }
        }
    }
}
