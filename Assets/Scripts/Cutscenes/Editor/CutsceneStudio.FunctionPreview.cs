using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;
using Effect = FunctionCall.RehearsalEffect;

namespace Steps.EditorTools
{
    public sealed partial class CutsceneStudio
    {
        readonly List<(float time, Effect effect, GameObject target, AnimationClip clip)> rehearsalCalls = new();
        readonly Dictionary<GameObject,Double> rehearsalModels = new();
        readonly Dictionary<Light,Light> rehearsalLights = new();

        sealed class FunctionFrame
        {
            public readonly Dictionary<GameObject,bool> visibility = new();
            public readonly Dictionary<Light,bool> lights = new();
            public readonly Dictionary<GameObject,(AnimationClip clip,float time)> animation = new();
        }

        static bool CanRehearseListener(UnityEvent evt, int index)
        {
            var target = evt.GetPersistentTarget(index);
            string method = evt.GetPersistentMethodName(index);
            return (target is GameObject && method == nameof(GameObject.SetActive)) ||
                (target is Light && method == "set_enabled") ||
                (target is StudioShot && method == nameof(StudioShot.Play)) ||
                (target is StepellierCutsceneShell && method == nameof(StepellierCutsceneShell.TeleportAway));
        }

        float PlanFunctionEffect(Beat beat, int index, float start)
        {
            var call = beat.segment.functionCall_List[index];
            float at = beat.start + start;
            if (call.rehearsalEffect != Effect.Automatic)
            {
                if (call.rehearsalTarget)
                    rehearsalCalls.Add((at,call.rehearsalEffect,call.rehearsalTarget,call.rehearsalClip));
                return 0f;
            }

            var evt = call.functionToActivate;
            var listeners = Segments.GetArrayElementAtIndex(beat.index).FindPropertyRelative(
                $"functionCall_List.Array.data[{index}].functionToActivate.m_PersistentCalls.m_Calls");
            float duration = 0f;
            for (int i=0; i<evt.GetPersistentEventCount(); i++)
            {
                if (evt.GetPersistentListenerState(i) == UnityEventCallState.Off || !CanRehearseListener(evt,i))
                    continue;
                var target = evt.GetPersistentTarget(i);
                var entry = listeners?.GetArrayElementAtIndex(i);
                bool value = entry?.FindPropertyRelative("m_Arguments.m_BoolArgument")?.boolValue == true;
                if (target is GameObject go)
                    rehearsalCalls.Add((at,value ? Effect.ShowObject : Effect.HideObject,go,null));
                else if (target is Light light)
                    rehearsalCalls.Add((at,value ? Effect.EnableLight : Effect.DisableLight,light.gameObject,null));
                else if (target is StepellierCutsceneShell shell)
                {
                    var controller = shell.TeleportController;
                    var clip = controller ? controller.animationClips.FirstOrDefault(c =>
                        c && c.name.IndexOf("Teleport",StringComparison.OrdinalIgnoreCase)>=0) : null;
                    if (clip) rehearsalCalls.Add((at,Effect.PlayAnimation,shell.gameObject,clip));
                    duration = StepellierCutsceneShell.TeleportDuration;
                    rehearsalCalls.Add((at+duration,Effect.HideObject,shell.gameObject,null));
                }
            }
            return duration;
        }

        FunctionFrame SampleFunctionEffects(float time)
        {
            var frame = new FunctionFrame();
            foreach (var call in rehearsalCalls)
            {
                if (call.time > time) break;
                if (!call.target) continue;
                switch (call.effect)
                {
                    case Effect.ShowObject:
                    case Effect.HideObject:
                        frame.visibility[call.target] = call.effect == Effect.ShowObject;
                        break;
                    case Effect.EnableLight:
                    case Effect.DisableLight:
                        if (call.target.TryGetComponent(out Light light))
                            frame.lights[light] = call.effect == Effect.EnableLight;
                        break;
                    case Effect.PlayAnimation:
                        if (call.clip) frame.animation[call.target] = (call.clip,time-call.time);
                        break;
                }
            }
            return frame;
        }

        static bool VisibleInRehearsal(GameObject go, FunctionFrame frame, GameObject assumedVisible = null)
        {
            for (var node=go.transform; node; node=node.parent)
            {
                if (frame.visibility.TryGetValue(node.gameObject,out bool visible))
                {
                    if (!visible) return false;
                }
                else if (!node.gameObject.activeSelf &&
                    (!assumedVisible || node != assumedVisible.transform && node.IsChildOf(assumedVisible.transform)))
                    return false;
            }
            return true;
        }

        static void ApplyFunctionEffects(Double model, FunctionFrame frame, bool castMember=false)
        {
            if (frame.visibility.Count > 0 || model.previewVisibilityApplied)
            {
                foreach (var node in model.nodes)
                {
                    if (!node.Key || !node.Value) continue;
                    bool visible = VisibleInRehearsal(node.Key.gameObject,frame,castMember ? model.original : null);
                    if (node.Value.gameObject.activeSelf != visible) node.Value.gameObject.SetActive(visible);
                }
                model.previewVisibilityApplied = frame.visibility.Count > 0;
            }

            foreach (var entry in frame.animation)
            {
                var animator = entry.Key.GetComponentInChildren<Animator>(true);
                var source = animator ? animator.transform : entry.Key.transform;
                if (model.nodes.TryGetValue(source,out var rig))
                    entry.Value.clip.SampleAnimation(rig.gameObject,Mathf.Min(entry.Value.time,entry.Value.clip.length));
            }
        }

        void RenderFunctionEffects(FunctionFrame frame, Action<Renderer> hide, List<(Light light,bool enabled)> changedLights)
        {
            foreach (var proxy in rehearsalModels.Values) proxy.root.gameObject.SetActive(false);
            var lights = new HashSet<Light>(frame.lights.Keys);
            var targets = new HashSet<GameObject>(frame.visibility.Keys);
            targets.UnionWith(frame.animation.Keys);
            foreach (var target in targets)
            {
                foreach (var light in target.GetComponentsInChildren<Light>(true)) lights.Add(light);

                bool needsProxy = VisibleInRehearsal(target,frame) &&
                    (!target.activeInHierarchy || frame.animation.ContainsKey(target)) &&
                    !doubles.Values.Any(model=>model.nodes.ContainsKey(target.transform) ||
                        model.original.transform.IsChildOf(target.transform));
                if (needsProxy)
                {
                    if (!rehearsalModels.TryGetValue(target,out var proxy))
                        rehearsalModels.Add(target,proxy=new Double(target,stage,false));
                    proxy.root.SetPositionAndRotation(target.transform.position,target.transform.rotation);
                    proxy.root.gameObject.SetActive(true);
                    ApplyFunctionEffects(proxy,frame);
                }

                foreach (var renderer in target.GetComponentsInChildren<Renderer>(true))
                    if (needsProxy || !VisibleInRehearsal(renderer.gameObject,frame)) hide(renderer);
            }

            foreach (var light in lights)
            {
                bool enabled = VisibleInRehearsal(light.gameObject,frame) &&
                    (frame.lights.TryGetValue(light,out bool value) ? value : light.enabled);
                if (light.gameObject.activeInHierarchy)
                {
                    if (light.enabled == enabled) continue;
                    changedLights.Add((light,light.enabled));
                    light.enabled = enabled;
                }
                else if (enabled)
                {
                    if (!rehearsalLights.TryGetValue(light,out var proxy))
                    {
                        proxy = Transient(light.name,stage).gameObject.AddComponent<Light>();
                        EditorUtility.CopySerialized(light,proxy);
                        rehearsalLights.Add(light,proxy);
                    }
                    proxy.transform.SetPositionAndRotation(light.transform.position,light.transform.rotation);
                    changedLights.Add((proxy,false));
                    proxy.enabled = true;
                }
            }
        }
    }
}
