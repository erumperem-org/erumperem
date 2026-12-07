using DG.Tweening;
using UnityEngine;

namespace Erumperem.Combat
{
    /// <summary>
    /// Muzzle flash de arma de fogo feito só com partículas: clarão curto, faíscas esticadas e um fiapo de fumaça.
    /// Montado em runtime (sem prefab) para o tamanho/posição acompanharem o cano; valores levemente sorteados a cada tiro.
    /// </summary>
    public static class MuzzleFlashVfx
    {
        private static readonly Color FlashColor = new(1f, 0.82f, 0.42f, 1f);
        private static readonly Color SparkHot = new(1f, 0.78f, 0.35f, 1f);
        private static readonly Color SparkCool = new(0.9f, 0.25f, 0.05f, 1f);
        private static readonly Color SmokeColor = new(0.55f, 0.55f, 0.55f, 0.28f);

        public static void Spawn(Vector3 position, Vector3 forward, Material flashMaterial, Material softMaterial, float scale = 1f)
        {
            if (flashMaterial == null && softMaterial == null) return;
            flashMaterial ??= softMaterial;
            softMaterial ??= flashMaterial;
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;

            var root = new GameObject("MuzzleFlashVfx").transform;
            root.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
            var s = scale * Random.Range(0.85f, 1.15f);

            BuildFlash(root, flashMaterial, s);
            BuildSparks(root, softMaterial, s);
            BuildSmoke(root, softMaterial, s);
            BuildLight(root, s);

            Object.Destroy(root.gameObject, 1.6f);
        }

        private static ParticleSystem NewSystem(Transform parent, string name, Material material, float duration)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = duration;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            return ps;
        }

        private static void BuildFlash(Transform root, Material material, float s)
        {
            var ps = NewSystem(root, "Flash", material, 0.1f);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f * s, 0.7f * s);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = FlashColor;

            ps.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 2, 3) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 0.01f;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.15f)));

            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = FadeGradient(Color.white, 0.55f);

            ps.Play();
        }

        private static void BuildSparks(Transform root, Material material, float s)
        {
            var ps = NewSystem(root, "Sparks", material, 0.1f);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.1f, 0.28f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f * s, 8f * s);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f * s, 0.05f * s);
            main.startColor = new ParticleSystem.MinMaxGradient(SparkHot, SparkCool);
            main.gravityModifier = 0.35f;

            ps.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 5, 9) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 16f;
            shape.radius = 0.015f;

            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = FadeGradient(Color.white, 1f);

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 3.5f;
            renderer.velocityScale = 0.04f;

            ps.Play();
        }

        private static void BuildSmoke(Transform root, Material material, float s)
        {
            var ps = NewSystem(root, "Smoke", material, 0.1f);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f * s, 1.1f * s);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f * s, 0.2f * s);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = SmokeColor;
            main.gravityModifier = -0.04f;

            ps.emission.SetBursts(new[] { new ParticleSystem.Burst(0.02f, 2, 4) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 22f;
            shape.radius = 0.02f;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.4f), new Keyframe(1f, 1.9f)));

            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = FadeGradient(Color.white, 0.05f);

            ps.Play();
        }

        private static void BuildLight(Transform root, float s)
        {
            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.7f, 0.35f);
            light.range = 3.5f * s;
            light.intensity = Random.Range(2.5f, 3.5f);
            light.shadows = LightShadows.None;
            DOTween.To(() => light.intensity, v => light.intensity = v, 0f, 0.09f)
                .SetEase(Ease.OutQuad)
                .SetTarget(light);
        }

        // Opaco até ~metade da vida (alphaStart), some até zero no fim.
        private static Gradient FadeGradient(Color tint, float alphaStart)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(tint, 0f), new GradientColorKey(tint, 1f) },
                new[] { new GradientAlphaKey(alphaStart, 0f), new GradientAlphaKey(alphaStart * 0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
            return g;
        }
    }
}
