using UnityEngine;
using UnityEngine.Rendering;

namespace Podz
{
    // One bounded emitter per effect per kitchen. The board, not the food, owns cleaning marks.
    // None of these particles has physics contacts or counts as a piece of a recipe.
    [DisallowMultipleComponent]
    internal sealed class PrepParticles : MonoBehaviour
    {
        ParticleSystem _chips, _crumbs, _smoke, _drops;
        Material _haze;

        static PrepParticles Effects()
        {
            if (!Kitchen.I) return null;
            if (!Kitchen.I.TryGetComponent<PrepParticles>(out var fx))
                fx = Kitchen.I.gameObject.AddComponent<PrepParticles>();
            return fx;
        }

        ParticleSystem Emitter(string label, Transform parent, bool board = false, bool smoke = false, bool water = false)
        {
            var go = new GameObject(label);
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = main.loop = false;
            main.duration = board ? 16 : 2;
            main.maxParticles = board ? 60 : water ? 20 : 36;
            main.simulationSpace = board ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
            main.startSize3D = !smoke;
            main.startRotation3D = !smoke;
            main.gravityModifier = board || smoke ? 0 : water ? .65f : 1;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, smoke ? AnimationCurve.Linear(0,.35f,1,1.65f)
                : AnimationCurve.EaseInOut(.76f,1,1,0));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (smoke)
            {
                var shader = Resources.Load<Shader>("TavernFood/PrepSmoke");
                if (shader && shader.isSupported) _haze = new Material(shader);
                renderer.sharedMaterial = _haze ? _haze : GameAssets.I.overlay;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                var fade = system.colorOverLifetime;
                fade.enabled = true;
                var ramp = new Gradient();
                ramp.SetKeys(new[] { new GradientColorKey(Color.white,0), new GradientColorKey(Color.white,1) },
                    new[] { new GradientAlphaKey(0,0), new GradientAlphaKey(1,.18f), new GradientAlphaKey(0,1) });
                fade.color = new ParticleSystem.MinMaxGradient(ramp);
            }
            else
            {
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.mesh = Resources.GetBuiltinResource<Mesh>(water ? "Sphere.fbx" : "Cube.fbx");
                renderer.sharedMaterial = GameAssets.I.lit;
                var tint = water ? new Color(.47f,.81f,.9f) : board ? new Color(.28f,.135f,.045f) : new Color(.66f,.32f,.13f);
                Prim.SetColor(renderer, tint, tint * .14f);
            }
            return system;
        }

        public static void Shatter(Vector3 contact, bool final)
        {
            var fx = Effects();
            if (!fx) return;
            if (!fx._chips) fx._chips = fx.Emitter("Shell fragments", fx.transform);
            if (!fx._chips.isPlaying) fx._chips.Play(false);
            int count = final ? 14 : 8;
            for (int i = 0; i < count; ++i)
            {
                float angle = i * 2.4f;
                float scale = .007f + (i % 4) * .002f;
                var chip = new ParticleSystem.EmitParams
                {
                    position = contact,
                    rotation3D = new Vector3(12*i, 27*i, 55*i),
                    angularVelocity3D = new Vector3(450, 320, -150),
                    velocity = new Vector3(Mathf.Cos(angle)*.46f, .76f + .14f*(i%5), Mathf.Sin(angle)*.46f),
                    startSize3D = new Vector3(scale, .003f, scale*.62f),
                    startLifetime = .21f + .026f*(i%5)
                };
                fx._chips.Emit(chip, 1);
            }
        }

        public static void Brush(Vector3 center, float from, float to)
        {
            const int count = 15;
            int first = (int)(count*from), end = (int)(count*to);
            if (end <= first || !Kitchen.I || !Kitchen.I.Board) return;
            var fx = Effects();
            var board = Kitchen.I.Board.transform;
            if (!fx._crumbs) fx._crumbs = fx.Emitter("Mushroom peelings", board, board:true);
            if (!fx._crumbs.isPlaying) fx._crumbs.Play(false);
            var local = board.InverseTransformPoint(center);
            for (int i = first; i < end; i++)
            {
                float x = local.x + .059f - .0085f*i;
                float z = local.z + ((i%3)==2 ? .064f : -.065f) + .015f*Mathf.Sin(i*2.1f);
                var crumb = new ParticleSystem.EmitParams
                {
                    position = new Vector3(Mathf.Clamp(x,-.267f,.267f), KitchenBoard.Top+.002f, Mathf.Clamp(z,-.17f,.17f)),
                    velocity = Vector3.zero,
                    rotation3D = new Vector3(0, 137*i, 0),
                    startSize3D = new Vector3(.008f + .003f*(i%4), .0025f, .003f+.001f*(i%3)),
                    startLifetime = 10f+i*.35f
                };
                fx._crumbs.Emit(crumb,1);
            }
        }

        // Count by crossed progress bands, not rendered frames. A reset to zero emits nothing.
        public static void Rinse(Bounds surface, float from, float to)
        {
            int first = Mathf.FloorToInt(12 * from), end = Mathf.FloorToInt(12 * to);
            if (end <= first) return;
            var fx = Effects();
            if (!fx) return;
            if (!fx._drops) fx._drops = fx.Emitter("Rinse droplets", fx.transform, water:true);
            if (!fx._drops.isPlaying) fx._drops.Play(false);
            for (int i = first; i < end; ++i)
            {
                float a = i * 2.4f;
                var offset = new Vector3(Mathf.Cos(a)*surface.extents.x*.86f, -.006f, Mathf.Sin(a)*surface.extents.z*.86f);
                var drop = new ParticleSystem.EmitParams {
                    position = surface.center + offset,
                    velocity = new Vector3(.055f*Mathf.Cos(a), -.12f, .055f*Mathf.Sin(a)),
                    startSize3D = new Vector3(.005f,.012f,.005f), startLifetime = .18f + (i%3)*.018f
                };
                fx._drops.Emit(drop,1);
            }
        }

        public static void Smoke(Vector3 center, float charred)
        {
            var fx = Effects();
            if (!fx) return;
            if (!fx._smoke) fx._smoke = fx.Emitter("Scorch smoke", fx.transform, smoke:true);
            if (!fx._smoke.isPlaying) fx._smoke.Play(false);
            float a = DTime.Now * 23;
            var puff = new ParticleSystem.EmitParams
            {
                position = center + new Vector3(Mathf.Cos(a)*.038f,.021f,Mathf.Sin(a)*.023f),
                velocity = new Vector3(.063f*Mathf.Cos(a),.23f + .11f*charred, .052f*Mathf.Sin(a)),
                startSize = .085f + .063f * charred,
                startLifetime = 1.1f,
                rotation = 90*a,
                startColor = new Color(.24f,.21f,.19f,.26f+.53f*charred)
            };
            fx._smoke.Emit(puff, 1);
        }

        void OnDestroy()
        {
            if (_haze) Destroy(_haze);
        }
    }
}
