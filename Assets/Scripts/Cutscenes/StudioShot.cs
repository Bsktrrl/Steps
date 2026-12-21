using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Optional listener. The manager invokes this after its own camera track every frame,
// including the final frame, via its existing function completion contract.
[AddComponentMenu("Steps/Cutscene Studio/Studio Shot")]
public sealed class StudioShot : MonoBehaviour
{
    public enum Motion { Straight, Curve, Orbit, Follow, Bezier, Circle }
    public enum CircleAxis { X, Y, Z }
    public enum Focus { None, Player, Object, Entity }
    public Motion path;
    public Vector3 curveOffset = Vector3.up * 2;
    public Vector3 outgoing = Vector3.forward*2, incoming = Vector3.back*2;
    public Focus target;
    public GameObject subject;
    public Vector3 aimOffset;
    public bool lookAt;
    public float orbitDegrees = 90;
    public Vector3 orbitAxis = Vector3.up;
    [Min(.01f)] public float orbitRadius = 4f;
    public float orbitStartAngle;
    public CircleAxis circleAxis = CircleAxis.Y;
    [Min(0)] public float circleDiameter = 2f;
    public Vector3 followOffset = new Vector3(0,2,-4);
    public bool localOffset;
    [Min(.01f)] public float seconds = 2;
    public AnimationCurve easing = AnimationCurve.EaseInOut(0,0,1,1);
    public bool zoom;
    public bool dollyZoom;
    [Min(.01f)] public float framingHeight = 3;
    [Range(1,179)] public float fieldOfView = 45;
    [Min(0)] public float shakeDegrees;
    [Min(0)] public float shakeFrequency = 8;
    public bool fade;
    public Color fadeColor = Color.black;
    [Min(0)] public float fadeDelay, fadeOut = .3f, hold = .2f, fadeIn = .3f;

    public List<Cue> cues = new();
    public bool IsOrbit => path == Motion.Orbit;
    public bool NeedsTarget => lookAt || IsOrbit || path == Motion.Follow || (zoom && dollyZoom);
    public float Length => Mathf.Max(.01f, seconds, fade ? fadeDelay + fadeOut + hold + fadeIn : 0);
    public float Progress(float time)
    {
        float u = Mathf.Clamp01(time / Mathf.Max(.01f,seconds));
        return easing == null || easing.length == 0 ? u : Mathf.Clamp01(easing.Evaluate(u));
    }

    public float Opacity(float time)
    {
        float t = time - fadeDelay;
        if (!fade || t < 0 || t >= fadeOut + hold + fadeIn) return 0;
        if (t < fadeOut) return Mathf.SmoothStep(0,1,t/fadeOut);
        return t <= fadeOut+hold ? 1 : Mathf.SmoothStep(1,0,(t-fadeOut-hold)/fadeIn);
    }

    // Shared by the Scene handles, monitor and runtime. The straight pose already
    // contains the manager's smooth start/end and choice-specific destination.
    public Pose Evaluate(Pose straight, Pose origin, Pose? focus, float time, Vector3? destination=null)
    {
        float u = Progress(time);
        var result = straight;
        if (path == Motion.Curve) result.position += curveOffset * (4*u*(1-u));
        if (path == Motion.Circle && circleDiameter > 0f && time > 0f && time < Mathf.Max(.01f, seconds))
            result.position += CircleOffset(u);
        if (path == Motion.Bezier && destination.HasValue)
        {
            var end=destination.Value;
            float v=1-u;
            result.position=v*v*v*origin.position + 3*v*v*u*(origin.position+outgoing)
                + 3*v*u*u*(end+incoming) + u*u*u*end;
        }
        if (focus.HasValue)
        {
            var pivot = focus.Value.position + aimOffset;
            if (IsOrbit)
            {
                var axis = orbitAxis.sqrMagnitude > .0001f ? orbitAxis.normalized : Vector3.up;
                var reference = Mathf.Abs(Vector3.Dot(axis, Vector3.back)) > .99f ? Vector3.right : Vector3.back;
                var radial = Vector3.ProjectOnPlane(reference, axis).normalized;
                var offset = Quaternion.AngleAxis(orbitStartAngle + orbitDegrees * u, axis) * radial;
                result.position = pivot + offset * Mathf.Max(.01f, orbitRadius);
                result.rotation = Quaternion.LookRotation(-offset, axis);
            }
            if (path == Motion.Follow)
                result.position = focus.Value.position + (localOffset ? focus.Value.rotation*followOffset : followOffset);
            var direction = pivot-result.position;
            if (!IsOrbit && lookAt && direction.sqrMagnitude > .000001f) result.rotation = Quaternion.LookRotation(direction);
        }
        if (shakeDegrees > 0 && time < seconds)
        {
            float phase = time * shakeFrequency * Mathf.PI*2;
            float amplitude = shakeDegrees * Mathf.Sin(Mathf.PI * Mathf.Clamp01(time/Mathf.Max(.01f,seconds)));
            result.rotation *= Quaternion.Euler(Mathf.Sin(phase)*amplitude,Mathf.Sin(phase*1.37f)*amplitude,0);
        }
        return result;
    }

    private Vector3 CircleOffset(float progress)
    {
        var axis = circleAxis switch
        {
            CircleAxis.X => Vector3.right,
            CircleAxis.Z => Vector3.forward,
            _ => Vector3.up
        };
        var radius = (circleAxis == CircleAxis.X ? Vector3.up : Vector3.right) * (circleDiameter * 0.5f);
        // Subtract the starting radius so the loop begins and ends on the authored path.
        return Quaternion.AngleAxis(360f * progress, axis) * radius - radius;
    }

    public float LensAt(float initial,float time,Pose camera,Pose? focus)
    {
        if(!zoom) return initial;
        if(!dollyZoom) return Mathf.Lerp(initial,fieldOfView,Progress(time));
        if(!focus.HasValue) return initial;
        float distance=Vector3.Distance(camera.position,focus.Value.position+aimOffset);
        return Mathf.Clamp(2*Mathf.Rad2Deg*Mathf.Atan2(framingHeight*.5f,Mathf.Max(.01f,distance)),1,179);
    }

    Image curtain;
    Unity.Cinemachine.CinemachineCamera lensOwner;
    float originalFov;
    bool ownsFov;
    static StudioShot zoomOwner;

    public void Play()
    {
        if (!isActiveAndEnabled || !CutSceneManager.Playing || !TryGetComponent<CutSceneManager>(out var manager)) return;
        var camera = manager.cutsceneCamera;
        if (!camera) return;
        // Studio creates one listener per segment, including on duplication.
        CutSceneCameraMovement motion = null;
        foreach (var scene in manager.cutScenesList)
        foreach (var segment in scene.cutsceneSegmentList)
            if (Find(segment) == this) motion = segment.cutSceneCameraMovement;
        if (motion == null) return;
        var body = MapManager.SpawnedPlayer && MapManager.SpawnedPlayer.TryGetComponent<PlayerManager>(out var player)
            ? player.playerBody : null;
        var subjectObject = TargetObject(body);
        foreach(var cue in cues) cue.Schedule(manager,body);
        float start = Time.time + motion.waitTime_Camera;
        bool first = true;
        Pose origin = default, straight = default, previous = default;
        float initial = camera.Lens.FieldOfView;
        float? releaseAt = null;
        manager.WaitForShot(() =>
        {
            if (!this || !isActiveAndEnabled || !camera) return true;
            if (releaseAt.HasValue) return Time.time >= releaseAt.Value;
            float elapsed = Time.time - start;
            if (elapsed < 0 && !first) return false;
            var tr = camera.transform;
            if (first || tr.position != previous.position || tr.rotation != previous.rotation)
                straight = new Pose(tr.position,tr.rotation);
            if (first)
            {
                first = false;
                origin = straight;
                if (zoom && !zoomOwner)
                {
                    zoomOwner = this;
                    lensOwner = camera;
                    originalFov = initial;
                    ownsFov = true;
                }
            }
            Pose? focus = subjectObject ? new Pose(subjectObject.transform.position,subjectObject.transform.rotation) : (Pose?)null;
            previous = Evaluate(straight,origin,focus,Mathf.Max(0f, elapsed),motion.cutsceneCameraEnd.cameraPos);
            tr.SetPositionAndRotation(previous.position,previous.rotation);
            if (elapsed < 0) return false;
            if (zoom) camera.Lens.FieldOfView = LensAt(initial,elapsed,previous,focus);
            if (fade) ApplyFade(Opacity(elapsed));
            if (elapsed < Length) return false;
            releaseAt = Time.time + motion.endDelay;
            return Time.time >= releaseAt.Value;
        });
    }

    internal GameObject TargetObject(GameObject playerBody) => target switch
    {
        Focus.Player => playerBody,
        Focus.Entity or Focus.Object => subject,
        _ => null
    };

    internal static StudioShot OrbitFor(CutSceneSegment segment)
    {
        var shot = Find(segment);
        return shot && shot.isActiveAndEnabled && shot.IsOrbit ? shot : null;
    }

    public static StudioShot Find(CutSceneSegment segment)
    {
        foreach (var call in segment.functionCall_List)
        {
            var evt = call.functionToActivate;
            for (int j=0; j<evt.GetPersistentEventCount(); j++)
                if (evt.GetPersistentTarget(j) is StudioShot shot && shot && evt.GetPersistentMethodName(j)==nameof(Play))
                    return shot;
        }
        return null;
    }

    [System.Serializable]
    public class Cue
    {
        public enum Action { Animation, FacialExpression, Light, Music, Particles, Visibility }
        public enum Gate { Always, WhenActive, WhenInactive }
        public Action action;
        public Gate condition;
        public GameObject conditionObject;
        [Min(0)] public float delay, duration;
        public bool player;
        public GameObject owner;
        public string animatorTrigger;
        public string blendShape;
        [Range(0,100)] public float weight=100;
        public Color color=Color.white;
        [Min(0)] public float intensity=1;
        [Range(0,1)] public float volume=1;
        public bool on=true;
        public bool Tween => action==Action.Light || action==Action.Music || action==Action.FacialExpression;
        public float End => delay+(Tween?duration:0);

        public void Schedule(CutSceneManager manager,GameObject body)
        {
            var go=player ? body : owner;
            float start=Time.time+delay;
            System.Action<float> apply=null;
            manager.WaitForFunctionCompletion(()=>
            {
                if(!go) return true;
                if(Time.time<start) return false;
                if(apply==null)
                {
                    if(condition!=Gate.Always && (!conditionObject || conditionObject.activeInHierarchy!=(condition==Gate.WhenActive)))
                        return true;
                    switch(action)
                    {
                        case Action.Animation:
                            var animator=go.GetComponentInChildren<Animator>();
                            if(animator && !string.IsNullOrEmpty(animatorTrigger)) animator.SetTrigger(animatorTrigger);
                            return true;
                        case Action.FacialExpression:
                            foreach(var face in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                            {
                                if(!face.sharedMesh || string.IsNullOrEmpty(blendShape)) continue;
                                int index=face.sharedMesh.GetBlendShapeIndex(blendShape);
                                if(index<0) continue;
                                float from=face.GetBlendShapeWeight(index);
                                apply=u=>{if(face) face.SetBlendShapeWeight(index,Mathf.Lerp(from,weight,u));};
                                break;
                            }
                            break;
                        case Action.Visibility:
                            // A cue must never disable its own manager or the player.
                            if(!manager.transform.IsChildOf(go.transform) && (!body || !body.transform.IsChildOf(go.transform)))
                                go.SetActive(on);
                            return true;
                        case Action.Particles:
                            var particles=go.GetComponentInChildren<ParticleSystem>(true);
                            if(particles) { if(on) particles.Play(); else particles.Stop(); }
                            return true;
                        case Action.Music:
                            var music=go.GetComponentInChildren<AudioSource>(true);
                            if(!music) return true;
                            float initial=music.volume;
                            apply=u=>{if(music) music.volume=Mathf.Lerp(initial,volume,u);};
                            break;
                        case Action.Light:
                            var lamp=go.GetComponentInChildren<Light>(true);
                            if(!lamp) return true;
                            float brightness=lamp.intensity;
                            var tint=lamp.color;
                            apply=u=>{
                                if(!lamp) return;
                                lamp.intensity=Mathf.Lerp(brightness,intensity,u);
                                lamp.color=Color.Lerp(tint,color,u);
                            };
                            break;
                    }
                }
                if(apply==null) return true;
                float progress=duration>0 ? Mathf.Clamp01((Time.time-start)/duration):1;
                apply(Mathf.SmoothStep(0,1,progress));
                return progress>=1;
            });
        }
    }

    void ApplyFade(float opacity)
    {
        if (opacity <= 0) { ClearFade(); return; }
        if (!curtain)
        {
            var canvas = new GameObject("Studio fade",typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32766;
            curtain = new GameObject("Tint",typeof(Image)).GetComponent<Image>();
            curtain.transform.SetParent(canvas.transform,false);
            curtain.raycastTarget = false;
            curtain.rectTransform.anchorMin = curtain.rectTransform.offsetMin = curtain.rectTransform.offsetMax = Vector2.zero;
            curtain.rectTransform.anchorMax = Vector2.one;
        }
        var tint = fadeColor;
        tint.a *= opacity;
        curtain.color = tint;
    }

    internal void ClearFade()
    {
        if (curtain) Destroy(curtain.transform.parent.gameObject);
        curtain = null;
    }

    void LateUpdate()
    {
        if ((ownsFov || curtain) && !CutSceneManager.Playing) Cleanup();
    }
    void OnDisable() => Cleanup();
    void Cleanup()
    {
        ClearFade();
        if (ownsFov && lensOwner) lensOwner.Lens.FieldOfView = originalFov;
        ownsFov = false;
        if (zoomOwner == this) zoomOwner = null;
    }
}
