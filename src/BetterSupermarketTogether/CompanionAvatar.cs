using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace BetterSupermarketTogether;

// Deliberately supports the pinned optional VRM only. It is not a general VRM importer:
// Base textures, retargeted native poses, bounded secondary motion and preset facial expressions; no MToon.
[DefaultExecutionOrder(10000)]
internal sealed class CompanionAvatar : MonoBehaviour
{
    internal Sprite Portrait { get; private set; }
    private GameObject _visual;
    private Animator _source;
    private CompanionPoseBridge _bridge;
    private CompanionSecondaryMotion _secondary;
    private CompanionApronContact _apron;
    private CompanionRicePose _ricePose;
    private CompanionIdlePose _idlePose;
    private CompanionGazePolicy _gaze=new CompanionGazePolicy();
    private float _gazeYaw,_gazePitch;
    private float _loadWeight,_stillWeight,_poseTime,_fill;
    internal bool WaitingForOrder;
    // Set by the companion every tick: player close, visible and in front; whether she is working.
    internal bool GazeAvailable,GazeWorking;
    // Face state lives here even before the model loads, so reactions set early still play.
    internal readonly CompanionFacePolicy Face=new CompanionFacePolicy(new System.Random());
    private CompanionFaceRig _faceRig;
    internal bool CanIdlePose => Ready && _ricePose==null && _idlePose==null;
    private readonly CompanionWavePolicy _wave=new CompanionWavePolicy();
    private Vector3 _lastEmployeePosition;
    internal Func<bool> WaveTaskFree;
    private bool WaveIdle => !GazeWorking && WaveTaskFree?.Invoke()==true && CompanionLife.NativeIdle(_employee);
    internal bool Waving => _idlePose?.IsWave==true && _wave.Settled;
    private long _reportedPoses;
    internal bool BeginIdlePose(int kind,Vector3? lookTarget=null)
    {
        if(!CanIdlePose)return false;
        return StartPose(kind,lookTarget,false);
    }
    private bool StartPose(int kind,Vector3? target,bool visit)
    {
        if((kind==CompanionMotionMath.Rubble || kind==CompanionMotionMath.Clean || kind==CompanionMotionMath.Fix ||
            kind==CompanionMotionMath.Wipe || kind==CompanionMotionMath.RubShoulder ||
            kind==CompanionMotionMath.Unwind || kind==CompanionMotionMath.Fatigue ||
            kind==CompanionMotionMath.Praise || kind==CompanionMotionMath.Listen) &&
            !CompanionLife.CanPose(_employee,visit))return false;
        if(kind==5)
        {
            if(!_wave.Settled || !WaveIdle || !CompanionLife.Idle(_employee))return false;
            // Visiting the social menu can already have started a welcome wave.
            if(Waving)return true;
            if(_idlePose!=null && !_idlePose.Light)return false;
        }
        // A glance that began while busy remains head-only for the whole
        // reaction, even if the employee arrives at the destination mid-gesture.
        bool headOnly=(kind==6 || kind==7) && !CompanionLife.CanPose(_employee,visit);
        _idlePose=new CompanionIdlePose(kind,Time.time,target,visit,headOnly);
        // One diagnostic per gesture type per binding. Never log player input.
        if((_reportedPoses & (1L<<kind))==0)
        {
            _reportedPoses|=1L<<kind;
            BetterSupermarketPlugin.Log.LogInfo($"Companion gesture started kind={kind} visit={visit} role={_employee.taskPriority} state={_employee.state} item={_employee.equippedItem}");
        }
        return true;
    }
    internal bool ReactingToVisit => _idlePose?.IsVisit == true;
    internal bool React(int kind, Vector3 eye) => Ready && _ricePose==null && StartPose(kind,eye,true);
    internal void StopIdlePose() => _idlePose?.Stop(Time.time);
    private Dictionary<string,Transform> _human;
    private float _riceStarted;
    internal bool Ready => _visual!=null && _visual.activeSelf && _bridge!=null && _human!=null && _human.ContainsKey("leftHand") && _human.ContainsKey("rightHand");
    private readonly CompanionAvatarRetry _retry = new CompanionAvatarRetry();
    private string _modelPath, _lastDiagnostic;
    private readonly List<UnityEngine.Object> _resources = new List<UnityEngine.Object>();
    private readonly List<Renderer> _hidden = new List<Renderer>();
    internal string Status { get; private set; } = "使用原有員工外觀。";
    private NPC_Info _employee;
    private Coroutine _load;
    internal int ResourceCount=>_resources.Count;

    internal void Bind(NPC_Info employee, string path)
    {
        if (employee == null) { if (_modelPath != null || _resources.Count>0 || _load != null) Clear(); return; }
        if (_employee != employee || _modelPath != path) { Clear(); _employee = employee; _modelPath = path; }
        if (_retry.Ready && (_source == null || _visual == null)) { Release(); _retry.Reset(); }
        if (_load != null || !_retry.Due(Time.unscaledTime)) return;
        if (!CompanionModelFile.Available(path)) { Status="使用原生員工外觀。選用模型請見安裝指南。"; _retry.Failed(Time.unscaledTime,30); return; }
        var candidates = employee.GetComponentsInChildren<Animator>(true)
            .Where(x => _visual == null || !x.transform.IsChildOf(_visual.transform))
            .Select(x => new { Animator=x, Bones=CompanionPoseBridge.Map(x, CompanionRigPolicy.Required, false) })
            .OrderByDescending(x => x.Bones.Count).ToArray();
        var candidate = candidates.FirstOrDefault();
        string[] missing = candidate == null ? CompanionRigPolicy.Required : CompanionRigPolicy.Required.Where(x=>!candidate.Bones.ContainsKey(x)).ToArray();
        if (missing.Length != 0 || candidate.Animator.GetComponentsInChildren<SkinnedMeshRenderer>(true).All(x=>x.sharedMesh==null || x.bones.Length==0))
        {
            Status="等待員工骨架載入／配對；會自動重試。";
            string diagnostic="animators="+candidates.Length+" missing="+string.Join(",",missing);
            if (_lastDiagnostic!=diagnostic) { _lastDiagnostic=diagnostic; BetterSupermarketPlugin.Log.LogInfo("Companion avatar waiting: "+diagnostic); }
            _retry.Failed(Time.unscaledTime); return;
        }
        _source=candidate.Animator;
        _hasCrouch=false;
        foreach(var parameter in _source.parameters)
            if(parameter.nameHash==CrouchFactor && parameter.type==AnimatorControllerParameterType.Float)
            {
                _hasCrouch=true;
                break;
            }
        _load = StartCoroutine(Load(path));
    }

    private IEnumerator Load(string path)
    {
        Status = "正在載入 DeepSeek 娘外觀……";
        yield return null;
        VrmData data = null;
        Exception failure = null;
        try { data = new VrmData(CompanionModelFile.ReadVerified(path)); }
        catch (Exception ex) { failure = ex; }
        if (failure != null) { Failed(failure); yield break; }
        var routine = Build(data);
        while (true)
        {
            bool more = false;
            try { more = routine.MoveNext(); }
            catch (Exception ex) { failure = ex; }
            if (failure != null) { Failed(failure); yield break; }
            if (!more) break;
            yield return routine.Current;
        }
        _load = null;
        _retry.Succeeded();
        Status = "DeepSeek 娘外觀已載入（原生骨架動作同步；房主本機可見）。";
        BetterSupermarketPlugin.Log.LogInfo("Companion avatar ready: source="+(_source.isHuman?"Humanoid":"Generic")+" mappedBones="+_bridge.Count);
    }

    private void Failed(Exception error)
    {
        _load = null; Release();
        _retry.Failed(Time.unscaledTime,30);
        Status = "模型未能載入，保留原有外觀；稍後會自動重試，詳情見日誌。";
        BetterSupermarketPlugin.Log.LogWarning("Companion avatar load failed: "+error.GetType().Name+": "+error.Message);
    }

    // Native views belong to Unity. Never keep one across a coroutine yield or Apply.
    private static void PadFaceTile(Texture2D texture, CompanionFaceAtlas.Tile tile, byte[] scratch, int channels, int red)
    {
        var pixels = texture.GetPixelData<byte>(0);
        int row = tile.Width * channels;
        for (int y = 0; y < tile.Height; ++y)
            NativeArray<byte>.Copy(pixels, tile.Offset(y, channels), scratch, y * row, row);
        CompanionFaceAtlas.Extend(scratch, tile.Width, tile.Height, channels, red);
        for (int y = 0; y < tile.Height; ++y)
            NativeArray<byte>.Copy(scratch, y * row, pixels, tile.Offset(y, channels), row);
    }

    private static IEnumerable PrepareFaceAtlas(Texture2D texture)
    {
        int channels = texture.format == TextureFormat.RGB24 ? 3 :
            texture.format == TextureFormat.RGBA32 || texture.format == TextureFormat.ARGB32 ||
            texture.format == TextureFormat.BGRA32 ? 4 : 0;
        int red = texture.format == TextureFormat.ARGB32 ? 1 : texture.format == TextureFormat.BGRA32 ? 2 : 0;
        if (channels == 0 || texture.width != CompanionFaceAtlas.Size || texture.height != CompanionFaceAtlas.Size ||
            texture.GetPixelData<byte>(0).Length != texture.width * texture.height * channels)
        {
            texture.Apply(false, true);
            BetterSupermarketPlugin.Log.LogWarning("Companion face padding skipped: unexpected atlas layout " + texture.format);
            yield break;
        }

        // Reuse one tile buffer during loading, never copy the full atlas or touch it per frame.
        var scratch = new byte[CompanionFaceAtlas.ScratchBytes(channels)];
        foreach (var tile in CompanionFaceAtlas.Tiles)
        {
            if (tile.Width * tile.Height > 200000) yield return null;
            PadFaceTile(texture, tile, scratch, channels, red);
        }
        texture.Apply(true, true); // Rebuild all mip levels and release the CPU copy.
        BetterSupermarketPlugin.Log.LogInfo("Companion face atlas padded: " + texture.format + " mips=" + texture.mipmapCount);
    }

    private IEnumerator Build(VrmData d)
    {
        // VrmData is constructed only after the size and SHA-256 check.
        _visual = new GameObject("DeepSeek-chan visual"); _visual.SetActive(false);
        _visual.transform.SetParent(_employee.transform, false);
        var nodes = (JArray)d.Json["nodes"];
        var transforms = new Transform[nodes.Count];
        for (int i = 0; i < nodes.Count; i++)
        {
            var obj = new GameObject((string)nodes[i]["name"] ?? "node_" + i);
            transforms[i] = obj.transform; obj.transform.SetParent(_visual.transform, false);
            transforms[i].localPosition = Vector(nodes[i]["translation"], Vector3.zero, true);
            transforms[i].localScale = Vector(nodes[i]["scale"], Vector3.one, false);
            var q = nodes[i]["rotation"] as JArray;
            transforms[i].localRotation = q == null ? Quaternion.identity : new Quaternion(-(float)q[0], -(float)q[1], (float)q[2], (float)q[3]);
        }
        for (int i = 0; i < nodes.Count; i++) if (nodes[i]["children"] is JArray children)
            foreach (var child in children) transforms[(int)child].SetParent(transforms[i], false);

        var textures = new Texture2D[((JArray)d.Json["images"]).Count];
        for (int i = 0; i < textures.Length; i++)
        {
            int view = (int)d.Json["images"][i]["bufferView"];
            textures[i] = new Texture2D(2,2,TextureFormat.RGBA32,true);
            _resources.Add(textures[i]);
            if (!ImageConversion.LoadImage(textures[i], d.ViewBytes(view), i != 0)) throw new IOException("Invalid texture");
            if (i == 0)
                foreach (var wait in PrepareFaceAtlas(textures[i])) yield return wait;
            // Preserve the small irises and embroidery on the hand-packed atlas.
            textures[i].filterMode = FilterMode.Trilinear;
            textures[i].anisoLevel = 4;
            textures[i].mipMapBias = -.45f;
            textures[i].wrapMode = TextureWrapMode.Clamp;
            yield return null;
        }
        var materials = new Material[((JArray)d.Json["materials"]).Count];
        for (int i = 0; i < materials.Length; i++)
        {
            var entry = d.Json["materials"][i];
            string alpha = (string)entry["alphaMode"] ?? "OPAQUE";
            bool scriptable = GraphicsSettings.currentRenderPipeline != null;
            var shader = scriptable
                ? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit")
                : Shader.Find(alpha == "MASK" ? "Unlit/Transparent Cutout" : alpha == "BLEND" ? "Unlit/Transparent" : "Unlit/Texture") ?? Shader.Find("Standard");
            if (shader == null) throw new IOException("No supported shader");
            var material = new Material(shader) { name = (string)entry["name"] };
            _resources.Add(material); materials[i] = material;
            int textureIndex = (int)(entry["pbrMetallicRoughness"]?["baseColorTexture"]?["index"] ?? -1);
            if (textureIndex >= 0) material.mainTexture = textures[(int)d.Json["textures"][textureIndex]["source"]];
            var color = entry["pbrMetallicRoughness"]?["baseColorFactor"] as JArray;
            if (color != null)
            {
                var tint = new Color((float)color[0],(float)color[1],(float)color[2],(float)color[3]);
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor",tint);
                else if (material.HasProperty("_Color")) material.SetColor("_Color",tint);
            }
            if (material.HasProperty("_Cull"))
            {
                var cull = d.UsesOutlineCulling((bool?)entry["doubleSided"] == true) ? CullMode.Back : CullMode.Off;
                material.SetInt("_Cull", (int)cull);
            }
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .08f);
            // The atlas already includes painted shadows. On a stripped Unlit shader,
            // give only the painted layer some fill under the shop ceiling.
            if (textureIndex>=0 && (bool?)entry["doubleSided"]==true &&
                material.HasProperty("_EmissionMap") && material.HasProperty("_EmissionColor"))
            {
                material.SetTexture("_EmissionMap",material.mainTexture);
                material.SetColor("_EmissionColor",Color.white*.32f);
                material.EnableKeyword("_EMISSION");
            }
            if (alpha == "MASK")
            {
                material.EnableKeyword("_ALPHATEST_ON");
                if (material.HasProperty("_AlphaClip")) material.SetFloat("_AlphaClip",1);
                if (material.HasProperty("_Cutoff")) material.SetFloat("_Cutoff", (float)(entry["alphaCutoff"] ?? .5f));
                material.SetOverrideTag("RenderType","TransparentCutout"); material.renderQueue=(int)RenderQueue.AlphaTest;
            }
            else if (alpha == "BLEND" && scriptable)
            {
                if (material.HasProperty("_Surface")) material.SetFloat("_Surface",1);
                if (material.HasProperty("_SrcBlend")) material.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);
                if (material.HasProperty("_DstBlend")) material.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
                if (material.HasProperty("_ZWrite")) material.SetInt("_ZWrite",0);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetOverrideTag("RenderType","Transparent"); material.renderQueue=(int)RenderQueue.Transparent;
            }
        }
        var byNode = new Dictionary<int,List<SkinnedMeshRenderer>>();
        for (int n = 0; n < nodes.Count; n++)
        {
            if (nodes[n]["mesh"] == null) continue;
            var meshJson = d.Json["meshes"][(int)nodes[n]["mesh"]];
            var targetNames = meshJson["extras"]?["targetNames"] as JArray;
            var skin = d.Json["skins"][(int)nodes[n]["skin"]];
            var bones = ((JArray)skin["joints"]).Select(x => transforms[(int)x]).ToArray();
            var bindPoses = d.Matrices((int)skin["inverseBindMatrices"]);
            foreach (var primitive in meshJson["primitives"])
            {
                var attributes = primitive["attributes"];
                var mesh = new Mesh { name = "DeepSeek primitive", indexFormat = IndexFormat.UInt32 };
                _resources.Add(mesh);
                var vertices=d.Vectors((int)attributes["POSITION"],true);
                string part=(string)meshJson["name"];
                mesh.vertices=vertices;
                mesh.normals = d.Vectors((int)attributes["NORMAL"],true);
                mesh.uv = d.Uvs((int)attributes["TEXCOORD_0"]);
                var skinWeights=d.Weights((int)attributes["JOINTS_0"],(int)attributes["WEIGHTS_0"]);
                mesh.boneWeights=skinWeights;
                var apronKeys=part=="dress3" ? new Vector3[4][] : null;
                mesh.bindposes = bindPoses;
                int materialIndex = (int)primitive["material"];
                bool doubleSided = (bool?)d.Json["materials"][materialIndex]["doubleSided"] == true;
                mesh.triangles = d.Indices((int)primitive["indices"], mesh.vertexCount,
                    doubleSided, materials[materialIndex].HasProperty("_Cull"), part=="Ink" ? CompanionCuffs.Lining : null);
                if (primitive["targets"] is JArray targets)
                    for (int t = 0; t < targets.Count; t++)
                    {
                        // Same handedness flip as the base vertices; only position deltas are authored.
                        var deltas = targets[t]["POSITION"] == null ? new Vector3[mesh.vertexCount] : d.Vectors((int)targets[t]["POSITION"], true);
                        if (deltas.Length != mesh.vertexCount) throw new IOException("Invalid morph target");
                        string name = (string)targetNames?[t] ?? "target_" + t;
                        mesh.AddBlendShapeFrame(name, 100f, deltas, null, null);
                        if(apronKeys!=null)
                        {
                            int slot=name switch { "apronLeft"=>0, "apronRight"=>1, "apronHem"=>2, "apronFold"=>3, _=>-1 };
                            if(slot>=0)apronKeys[slot]=deltas;
                        }
                        if (t % 8 == 7) yield return null;
                    }
                if(part=="body" || apronKeys!=null)
                {
                    if(_apron==null)_apron=new CompanionApronContact(bones,bindPoses);
                    _apron.Sample(apronKeys!=null,vertices,skinWeights,apronKeys);
                }
                mesh.RecalculateBounds();
                var obj = new GameObject("Mesh"); obj.transform.SetParent(transforms[n],false);
                var renderer = obj.AddComponent<SkinnedMeshRenderer>();
                renderer.sharedMesh = mesh; renderer.bones = bones; renderer.rootBone = transforms[(int)d.Json["extensions"]["VRMC_vrm"]["humanoid"]["humanBones"]["hips"]["node"]];
                // The base surface and ink shell share the exact same four-weight skin.
                renderer.quality=SkinQuality.Bone4;
                renderer.sharedMaterial = materials[materialIndex];
                renderer.updateWhenOffscreen = true;
                if (!byNode.TryGetValue(n, out var list)) byNode[n] = list = new List<SkinnedMeshRenderer>();
                list.Add(renderer);
            }
            yield return null;
        }
        var human = new Dictionary<string,Transform>();
        foreach (var bone in (JObject)d.Json["extensions"]["VRMC_vrm"]["humanoid"]["humanBones"])
        {
            human.Add(bone.Key,transforms[(int)bone.Value["node"]]);
        }
        Portrait = CompanionPortrait.Render(_visual, human["head"], human["hips"], _resources, .032f);
        _bridge = new CompanionPoseBridge(_source,_visual.transform,human);
        _human=human;
        _faceRig = new CompanionFaceRig(d.Json["extensions"]["VRMC_vrm"]["expressions"], byNode);
        if (_faceRig.Presets == 0) _faceRig = null;
        _secondary = new CompanionSecondaryMotion(d.Json["extensions"]?["VRMC_springBone"],transforms,_visual.transform,human["hips"]);
        if (!_bridge.Apply()) throw new InvalidOperationException("Native rig changed while loading");
        _visual.SetActive(true);
        foreach (var renderer in _source.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (renderer.enabled) { _hidden.Add(renderer); renderer.enabled = false; }
    }

    // RPC item 5 uses one visual Tray child and two sibling IK markers.
    // Only reposition this companion's child. The machine, box dummy, targets
    // and networked item state stay in their native coordinate systems.
    private Transform _trayVisual, _trayParent;
    private Vector3 _trayHome;

    private void ReleaseTray()
    {
        if(_trayVisual!=null && _trayParent!=null && _trayVisual.parent==_trayParent)
            _trayVisual.localPosition=_trayHome;
        _trayVisual=_trayParent=null;
    }

    private bool LowerTray(int equipped)
    {
        var item=equipped==5 && !_employee.employeeDismissed ? _employee.instantiatedOBJ : null;
        var holder=item!=null ? item.transform : null;
        // A pooled item can be reparented before the equipped-item field changes.
        if(holder==null || !holder.IsChildOf(_employee.transform))
        {
            ReleaseTray();
            return false;
        }
        if(_trayParent!=holder || _trayVisual==null || _trayVisual.parent!=holder)
        {
            ReleaseTray();
            var tray=holder.Find("Tray");
            if(tray==null)return false;
            _trayVisual=tray;
            _trayParent=holder;
            _trayHome=tray.localPosition;
        }
        _trayVisual.localPosition=_trayHome+holder.InverseTransformVector(CompanionPoseBridge.TrayOffset(_employee.transform));
        return true;
    }

    private bool _hasCrouch;
    private static readonly int CrouchFactor=Animator.StringToHash("CrouchFactor");
    private static readonly int WalkState=Animator.StringToHash("Walk");
    private static readonly int RunState=Animator.StringToHash("Run");
    private static bool IsTravel(int state) => state==WalkState || state==RunState;
    private bool Travelling()
    {
        if(_source==null || !_source.isActiveAndEnabled || !_source.isInitialized || _source.layerCount==0)return false;
        // BaseController also blends CrouchWalking into Walk and Run.
        if(_hasCrouch && _source.GetFloat(CrouchFactor)>.22f)return false;
        if(IsTravel(_source.GetCurrentAnimatorStateInfo(0).shortNameHash))return true;
        return _source.IsInTransition(0) && IsTravel(_source.GetNextAnimatorStateInfo(0).shortNameHash);
    }

    private void LateUpdate()
    {
        if (_bridge == null || _visual == null || !_visual.activeSelf || _employee==null) { ReleaseTray();_brush?.Hide();return; }
        var equipped = _employee.equippedItem;
        if (!_bridge.Apply(equipped>=1 && equipped<=5,LowerTray(equipped),Travelling()))
        { Release(); _retry.Reset(); Status="員工模型已變更，正在重新載入外觀。"; return; }
        // Use the same bounded base during work and idle. A state change can no
        // longer switch between an unfiltered native key and a forward-looking head.
        _bridge.AlignRestingHead();
        if(_employee!=null)
        {
            var position=_employee.transform.position;
            _wave.Observe(Time.deltaTime,WaveIdle,Vector3.Distance(position,_lastEmployeePosition));
            _lastEmployeePosition=position;
        }
        else _wave.Reset();
        if(_idlePose!=null)
        {
            bool held=_employee!=null && _employee.equippedItem!=0;
            if (_employee==null || _employee.employeeDismissed || (held && !_idlePose.Light))
                _idlePose=null;
            else
            {
                if (_idlePose.IsWave)
                {
                    if(!_wave.Settled)_idlePose.Stop(Time.time);
                }
                else if (_idlePose.IsHighFive && CompanionLife.Moving(_employee)) _idlePose.Stop(Time.time);
                else if (!_idlePose.Light && !_idlePose.IsHighFive &&
                    !CompanionLife.CanPose(_employee,_idlePose.IsVisit)) _idlePose.Stop(Time.time);
                bool headOnly=held || _idlePose.Light && !CompanionLife.CanPose(_employee,_idlePose.IsVisit);
                if (!_idlePose.Apply(Time.time,_bridge,_human,_employee.transform,headOnly)) _idlePose=null;
            }
        }
        if(_employee!=null && _idlePose==null && _ricePose==null)
        {
            bool box=_employee.equippedItem==1 && _employee.boxNumberOfProducts>0;
            if(box)_fill=Mathf.Clamp01((float)_employee.boxNumberOfProducts/Mathf.Max(1,CompanionWorkWorld.BoxSize(_employee.boxProductID)));
            bool stopped=(box || WaitingForOrder && _employee.equippedItem==0) && !CompanionLife.Moving(_employee);
            _loadWeight=Mathf.MoveTowards(_loadWeight,box?1:0,Time.deltaTime*5);
            _stillWeight=Mathf.MoveTowards(_stillWeight,stopped?1:0,Time.deltaTime*(stopped?1.2f:5));
            if(_loadWeight>0 || _stillWeight>0)
            {
                _poseTime+=Time.deltaTime;
                _bridge.Carry(CompanionMotionMath.CarryPose(_poseTime,_fill,_loadWeight,_stillWeight),_human,_employee.transform,box?_loadWeight:0);
                if(box && _stillWeight>0 && _human.TryGetValue("head",out var gaze))
                {
                    float cycle=_poseTime%11;
                    float glance=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2,2.6f,cycle))*
                        (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(3.1f,3.9f,cycle)));
                    gaze.rotation=Quaternion.AngleAxis(11*glance*_stillWeight,_employee.transform.right)*gaze.rotation;
                }
            }
        }
        else _loadWeight=_stillWeight=0;
        _ricePose?.ApplyBody(Time.time-_riceStarted);
        ApplyGaze();
        _bridge.SmoothHead(Time.deltaTime);
        _ricePose?.ApplyHands(Time.time-_riceStarted);
        var motion=_bridge.Motion;
        var face=Face.Update(Time.time,Time.deltaTime,motion);
        _faceRig?.Apply(face);
        _secondary?.Apply(Time.deltaTime,motion,_bridge.HairSweep);
        _apron?.Apply(_bridge,_employee.transform,_human["hips"]);
        ApplyDebrisVisual(motion);
    }

    private float _sweepAngle, _sweepVelocity;
    private CompanionSweepBrush _brush;
    private bool _brushUnavailable;
    private void ApplyDebrisVisual(CompanionMotionMath.Pose pose)
    {
        bool sweeping=_idlePose?.IsRubble==true;
        if(!sweeping && _brush!=null)_brush.Hide();
        if(!sweeping && (_employee.equippedItem!=0 || _ricePose!=null || _idlePose!=null))
        { _sweepAngle=_sweepVelocity=0;return; }
        if(!sweeping && Mathf.Abs(_sweepAngle)<.1f && Mathf.Abs(_sweepVelocity)<1f)
        { _sweepVelocity=_sweepAngle=0;return; }
        var frame=_employee.transform;
        var feet=(_human["leftFoot"].position+_human["rightFoot"].position)*.5f;
        Vector3 flat=Vector3.ProjectOnPlane((_idlePose?.GroundTarget??feet)-feet,frame.up);
        float desired=flat.sqrMagnitude>.0025f ? Vector3.SignedAngle(frame.forward,flat,frame.up) : 0;
        _sweepAngle=Mathf.SmoothDampAngle(_sweepAngle,desired,ref _sweepVelocity,.15f,420f,Time.deltaTime);
        _sweepAngle=Mathf.DeltaAngle(0,_sweepAngle);
        // Apply resets the visual root each frame. Pivot just the skin around the
        // midpoint of the feet, never the networked employee, hitbox or NavMeshAgent.
        _visual.transform.RotateAround(feet,frame.up,_sweepAngle);
        if(!sweeping || _brushUnavailable)return;
        try
        {
            _brush??=new CompanionSweepBrush();
            var forward=Quaternion.AngleAxis(_sweepAngle,frame.up)*frame.forward;
            var height=_bridge.BindHeight;
            _brush.Place(feet,forward,frame.up,_human["rightHand"].position,height,flat.magnitude,pose);
        }
        catch(Exception ex)
        {
            _brushUnavailable=true;_brush?.Dispose();_brush=null;
            BetterSupermarketPlugin.Log.LogWarning("Sweep brush unavailable: "+ex.GetType().Name);
        }
    }
    private void OnDisable() { ReleaseTray();_brush?.Hide(); }

    // Additive head/neck look-at over the native pose; poses and eating take precedence.
    private void ApplyGaze()
    {
        var camera=Camera.main;
        Face.LookAt();
        bool free=_idlePose==null && _ricePose==null && camera!=null && _employee!=null;
        bool visible=_gaze.Visible(Time.time,GazeAvailable,free);
        float weight=(float)_gaze.Update(Time.time,Time.deltaTime,visible,GazeWorking,UnityEngine.Random.value);
        if (weight<=.001f || !free || !_human.TryGetValue("head",out var head))
        {
            _gazeYaw=_gazePitch=0;
            return;
        }
        var root=_employee.transform;Vector3 up=root.up;
        Vector3 delta=camera.transform.position-head.position,flat=Vector3.ProjectOnPlane(delta,up);
        float yaw=visible ? CompanionRigPolicy.PassiveYaw(Vector3.SignedAngle(root.forward,flat,up)) : 0;
        float pitch=visible ? Mathf.Clamp(-Mathf.Atan2(Vector3.Dot(delta,up),flat.magnitude)*Mathf.Rad2Deg,-15,12) : 0;
        float follow=1-Mathf.Exp(-8*Time.deltaTime);
        _gazeYaw=Mathf.Lerp(_gazeYaw,yaw,follow);_gazePitch=Mathf.Lerp(_gazePitch,pitch,follow);
        Quaternion Turn(float y,float p){var turn=Quaternion.AngleAxis(y,up);return Quaternion.AngleAxis(p,turn*root.right)*turn;}
        if(_human.TryGetValue("neck",out var neck))
        {
            neck.rotation=Turn(_gazeYaw*.35f*weight,_gazePitch*.3f*weight)*neck.rotation;
            head.rotation=Turn(_gazeYaw*.65f*weight,_gazePitch*.7f*weight)*head.rotation;
        }
        else head.rotation=Turn(_gazeYaw*weight,_gazePitch*weight)*head.rotation;
        if (visible && _faceRig != null)
        {
            // VRM +Z is mirrored into Unity -Z. Use the remaining angle after
            // the neck and head turn, with the existing visibility/attention gate.
            Vector3 direction = head.InverseTransformDirection(delta.normalized);
            Face.LookAt(direction.x, direction.y, -direction.z, weight);
        }
    }

    internal bool BeginRicePose(int product)
    {
        if(!Ready || _ricePose!=null)return false;
        _idlePose=null;
        try { _ricePose=new CompanionRicePose(_bridge,_human,_employee.transform,product);_riceStarted=Time.time;return true; }
        catch(Exception error) { EndRicePose();BetterSupermarketPlugin.Log.LogWarning("Rice pose unavailable: "+error.GetType().Name);return false; }
    }
    internal void EndRicePose() { _ricePose?.Dispose();_ricePose=null; }

    private static Vector3 Vector(JToken t,Vector3 fallback,bool reverse) => t is JArray ? new Vector3((float)t[0],(float)t[1],(reverse?-1:1)*(float)t[2]) : fallback;
    internal void Clear() { if (_load != null) StopCoroutine(_load); _load=null; _employee=null; _modelPath=_lastDiagnostic=null; Release(); _retry.Reset(); Status="使用原有員工外觀。"; }
    private void Release()
    {
        _wave.Reset();
        ReleaseTray();
        _reportedPoses=0;
        _brush?.Dispose();_brush=null;_brushUnavailable=false;_sweepAngle=_sweepVelocity=0;
        _gaze = new CompanionGazePolicy();
        Face.ClearGaze();
        _gazeYaw=_gazePitch=0;
        GazeAvailable=GazeWorking=false;
        EndRicePose();_idlePose=null;_human=null; Portrait=null;_faceRig=null;
        _bridge?.Restore(); _bridge=null; _secondary=null; _apron=null;
        foreach (var renderer in _hidden) if (renderer != null) renderer.enabled=true;
        _hidden.Clear();
        if (_visual != null) { _visual.SetActive(false); Destroy(_visual); }
        _visual=null; _source=null;
        foreach (var resource in _resources) if (resource != null) Destroy(resource);
        _resources.Clear();
    }
    private void OnDestroy() => Clear();

    private sealed class VrmData
    {
        internal readonly JObject Json;
        private readonly byte[] _bytes;
        private readonly int _binary;
        internal bool UsesOutlineCulling(bool doubleSided) =>
            CompanionMeshAccessor.UsesOutlineCulling(doubleSided);
        internal VrmData(byte[] bytes)
        {
            if (BitConverter.ToUInt32(bytes,0)!=0x46546c67 || BitConverter.ToUInt32(bytes,4)!=2) throw new IOException("Invalid GLB");
            int jsonLength=BitConverter.ToInt32(bytes,12);
            Json=JObject.Parse(Encoding.UTF8.GetString(bytes,20,jsonLength));
            _bytes=bytes; _binary=20+jsonLength+8;
        }
        internal byte[] ViewBytes(int index)
        {
            var view=Json["bufferViews"][index]; int length=(int)view["byteLength"];
            var result=new byte[length]; Buffer.BlockCopy(_bytes,_binary+(int)(view["byteOffset"]??0),result,0,length); return result;
        }
        private CompanionMeshAccessor Accessor(int index, string shape, int dimensions)
        {
            var entry = Json["accessors"][index];
            if ((string)entry["type"] != shape || entry["bufferView"] == null || entry["sparse"] != null)
                throw new IOException("Unsupported model accessor layout");
            var view = Json["bufferViews"][(int)entry["bufferView"]];
            return new CompanionMeshAccessor(_bytes, _binary, (int)(view["byteOffset"] ?? 0), (int)view["byteLength"],
                (int)(entry["byteOffset"] ?? 0), (int)(view["byteStride"] ?? 0), (int)entry["count"],
                (int)entry["componentType"], dimensions, (bool)(entry["normalized"] ?? false));
        }

        internal Vector3[] Vectors(int index, bool reverse)
        {
            var value = Accessor(index, "VEC3", 3);
            var data = new Vector3[value.Count];
            for (int i = 0; i < data.Length; ++i)
                data[i] = new Vector3(value.Read(i, 0), value.Read(i, 1), (reverse ? -1 : 1) * value.Read(i, 2));
            return data;
        }

        internal Vector2[] Uvs(int index)
        {
            var value = Accessor(index, "VEC2", 2);
            var data = new Vector2[value.Count];
            for (int i = 0; i < data.Length; ++i)
                data[i] = new Vector2(value.Read(i, 0), 1 - value.Read(i, 1));
            return data;
        }

        internal int[] Indices(int index, int vertexCount, bool doubleSided = false, bool canDisableCulling = true, int[] lining = null) =>
            Accessor(index, "SCALAR", 1).Triangles(vertexCount,
                CompanionMeshAccessor.NeedsBackfaces(doubleSided, canDisableCulling), lining);

        internal BoneWeight[] Weights(int joints, int weights)
        {
            var j = Accessor(joints, "VEC4", 4);
            var w = Accessor(weights, "VEC4", 4);
            if (j.Count != w.Count) throw new IOException("Invalid skin weights");
            var data = new BoneWeight[j.Count];
            for (int i = 0; i < data.Length; ++i)
                data[i] = new BoneWeight {
                    boneIndex0 = (int)j.Read(i, 0), boneIndex1 = (int)j.Read(i, 1),
                    boneIndex2 = (int)j.Read(i, 2), boneIndex3 = (int)j.Read(i, 3),
                    weight0 = w.Read(i, 0), weight1 = w.Read(i, 1), weight2 = w.Read(i, 2), weight3 = w.Read(i, 3)
                };
            return data;
        }

        internal Matrix4x4[] Matrices(int index)
        {
            var value = Accessor(index, "MAT4", 16);
            var data = new Matrix4x4[value.Count];
            for (int i = 0; i < data.Length; ++i)
                for (int k = 0; k < 16; ++k)
                    data[i][k] = (k / 4 == 2 ^ k % 4 == 2 ? -1 : 1) * value.Read(i, k);
            return data;
        }
    }
}
