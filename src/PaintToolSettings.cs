using System;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    internal enum BrushRecipe { Paint, Erase, Blur, Smudge, Mix }

    [Serializable]
    internal sealed class BrushMix
    {
        public float paint = 1f, erase, blur, smudge, mixing = .25f;
        public BlurBrushSampleMode sample;

        public BrushPressureBinding pressurePaint = new(), pressureErase = new(), pressureBlur = new(), pressureSmudge = new();
        public bool pickup, pickupAutoClean = true;
        public float pickupAmount = .6f, pickupRetention = .8f, pickupRadius = 1f, pickupDetail = .5f;
        public BrushPressureBinding pressurePickup = new(), pressureRetention = new();
        public bool reservoir;
        public float load = 1f, refill, depletion = .35f;

        internal BrushMix Copy()
        {
            var copy = (BrushMix)MemberwiseClone();
            copy.pressurePaint = pressurePaint.Copy();
            copy.pressureErase = pressureErase.Copy();
            copy.pressureBlur = pressureBlur.Copy();
            copy.pressureSmudge = pressureSmudge.Copy();
            copy.pressurePickup = pressurePickup.Copy();
            copy.pressureRetention = pressureRetention.Copy();
            return copy;
        }

        internal Vector4 Amounts(bool pressure, float value) => pressure
            ? new Vector4(paint * pressurePaint.Evaluate(value), erase * pressureErase.Evaluate(value),
                blur * pressureBlur.Evaluate(value), smudge * pressureSmudge.Evaluate(value))
            : new Vector4(paint, erase, blur, smudge);

        internal float RetouchFlow(BrushDynamics dynamics, float pressure, bool finger) =>
            dynamics.RetouchFlow(pressure) * (dynamics.pressure ? (finger ? pressureSmudge : pressureBlur).Evaluate(pressure) : 1f);

        // Integrate supply into empty space and use of remaining pigment per brush diameter.
        internal float AdvanceLoad(float level, float diameters, float coverage)
        {
            float rate = refill + depletion * coverage;
            if (rate <= 0 || diameters <= 0) return level;
            return Mathf.Lerp(level, refill / rate, 1f - Mathf.Exp(-rate * diameters));
        }

        internal bool PicksUp => pickup && pickupAmount > 0 && paint > 0;
        internal bool Samples => blur > 0 || smudge > 0 || PicksUp;
        internal bool Empty => !Samples && paint <= 0 && erase <= 0;
        internal BrushRecipe Recipe => (paint, erase, blur, smudge) switch
        {
            (> 0, 0, 0, 0) => BrushRecipe.Paint,
            (0, > 0, 0, 0) => BrushRecipe.Erase,
            (0, 0, > 0, 0) => BrushRecipe.Blur,
            (0, 0, 0, > 0) => BrushRecipe.Smudge,
            _ => BrushRecipe.Mix
        };

        internal static BrushMix Create(BrushRecipe recipe) => recipe switch
        {
            BrushRecipe.Erase => new BrushMix { paint = 0, erase = 1 },
            BrushRecipe.Blur => new BrushMix { paint = 0, blur = 1 },
            BrushRecipe.Smudge => new BrushMix { paint = 0, smudge = .8f },
            BrushRecipe.Mix => new BrushMix { paint = .35f, smudge = .65f, blur = .15f },
            _ => new BrushMix()
        };

        internal void Normalize()
        {
            static float Unit(float value) => float.IsFinite(value) ? Mathf.Clamp01(value) : 0;
            pressurePaint ??= new(); pressureErase ??= new(); pressureBlur ??= new(); pressureSmudge ??= new();
            pressurePickup ??= new(); pressureRetention ??= new();
            pickupAmount = Unit(pickupAmount); pickupRetention = Unit(pickupRetention);
            pickupRadius = Unit(pickupRadius); pickupDetail = Unit(pickupDetail);
            load = Unit(load); refill = Unit(refill); depletion = Unit(depletion);
            paint = Unit(paint); erase = Unit(erase); blur = Unit(blur);
            smudge = Unit(smudge); mixing = Unit(mixing);
            if (!Enum.IsDefined(typeof(BlurBrushSampleMode), sample)) sample = BlurBrushSampleMode.CurrentLayer;
        }
    }

    [Serializable]
    internal sealed class PaintToolSettings
    {
        public PaintToolMode tool = PaintToolMode.Brush;
        public Color brushColor = Color.white;
        public Color secondaryBrushColor = Color.black;
        public float brushSize = 32f;
        public float brushHardness = 0.8f;
        public float brushSpacing = 0.16f;
        public BrushDynamics dynamics = new BrushDynamics();
        public StrokeSmoothingSettings smoothing = new StrokeSmoothingSettings();
        public string brushTipGuid;
        public long brushTipLocalId;
        public System.Collections.Generic.List<BrushParameterTextureReference> hlslTextureReferences = new System.Collections.Generic.List<BrushParameterTextureReference>();
        public string brushTipPresetPath;
        [NonSerialized] private Texture2D ownedPresetTip;
        public string clipboardTipId;
        [NonSerialized] private bool tipRestoreFailed;

        internal bool MissingTip => !dynamics.HasTip && (dynamics.source == BrushTipSource.HLSL ||
            !string.IsNullOrEmpty(brushTipGuid) || !string.IsNullOrEmpty(brushTipPresetPath) || !string.IsNullOrEmpty(clipboardTipId));

        internal void SetTipSource(BrushTipSource source)
        {
            if(source==BrushTipSource.HLSL)
            {
                ApplyHlsl(dynamics.hlslCode,dynamics.hlslParameters,dynamics.hlslResolution);
                return;
            }
            SetBrushTip(null);
            dynamics.source=source;
        }

        internal void ApplyHlsl(string code, System.Collections.Generic.List<ShaderParameter> values, int resolution)
        {
            var parameters=BrushTipProgram.Parse(code,out _);
            ShaderMetadata.PreserveValues(parameters,values);
            if (dynamics.hlslProgram == null) BrushParameterTextureReference.Restore(parameters, hlslTextureReferences);
            var textureReferences = BrushParameterTextureReference.Capture(parameters);
            dynamics.ApplyHlsl(code,parameters,resolution);
            hlslTextureReferences = textureReferences;
            ReleaseOwnedTip();
            brushTipGuid=brushTipPresetPath=clipboardTipId=string.Empty; brushTipLocalId=0;
            tipRestoreFailed=false;
        }

        internal void AdoptClipboardTip(Texture2D texture)
        {
            byte[] png=texture.EncodeToPNG();
            using var hash=SHA256.Create();
            string id=BitConverter.ToString(hash.ComputeHash(png)).Replace("-","").ToLowerInvariant();
            string path=ClipboardTipPath(id);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if(!File.Exists(path))File.WriteAllBytes(path,png);
            ReleasePresetTip();
            dynamics.tip=ownedPresetTip=texture;
            dynamics.source=BrushTipSource.Standard;
            clipboardTipId=id;
            brushTipGuid=brushTipPresetPath=string.Empty;brushTipLocalId=0;
        }
        private static string ClipboardTipPath(string id)
        {
            if(id.Length!=64 || !System.Text.RegularExpressions.Regex.IsMatch(id,"^[0-9a-f]+$"))
                throw new FormatException("Invalid brush image cache identifier.");
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WhimTex","BrushTips",id+".png");
        }
        public int pencilSize = 1;
        public PencilShape pencilShape = PencilShape.Circle;
        public FillSampleMode fillSampleMode = FillSampleMode.CurrentLayer;
        public bool fillContiguous = true;
        public int fillTolerance = 32;
        public bool fillAntialias = true;
        public int fillExpand;
        public BrushMix mix = new BrushMix();
        internal string Preset, PresetSnapshot, PresetRevision;

        internal bool HasPresetConflict(string path, string revision) =>
            Preset == path && !string.IsNullOrEmpty(PresetRevision) && PresetRevision != revision;

        internal static PaintToolSettings RightBrush() => new PaintToolSettings
        {
            mix = BrushMix.Create(BrushRecipe.Erase)
        };

        // Keep the native Gaussian and pixel transport paths for plain round retouching.
        internal BrushRecipe StrokeRecipe => ResolveRecipe(mix, dynamics, brushSpacing);

        internal static BrushRecipe ResolveRecipe(BrushMix mix, BrushDynamics dynamics, float brushSpacing)
        {
            var recipe = mix.Recipe;
            if (recipe is not (BrushRecipe.Smudge or BrushRecipe.Blur)) return recipe;
            return RoundRetouch(dynamics, brushSpacing) ? recipe : BrushRecipe.Mix;
        }

        internal static bool RoundRetouch(BrushDynamics dynamics, float spacing) =>
            !dynamics.HasTip && !dynamics.UsesSdfGradient && dynamics.sizeJitter <= 0 &&
            dynamics.scatter <= 0 && !dynamics.HasTint && !dynamics.PressureOpacity &&
            !(dynamics.pressure && dynamics.pressureSize.enabled) && Mathf.Approximately(spacing, .16f);

        public float healingSize = 32f;
        public float healingHardness = .8f;
        public int healingSearch = 64;
        public HealingSampleMode healingSample = HealingSampleMode.CurrentLayer;
        public HealingQuality healingQuality = HealingQuality.Balanced;
        public bool healingTransparentOnly;

        internal static float GetSizeShortcutStep(float size) => Mathf.Max(1f, Mathf.Floor(size * 0.1f));

        internal string EncodePreferences()
        {
            RememberBrushTip();
            var data = Newtonsoft.Json.Linq.JObject.Parse(JsonUtility.ToJson(this));
            // Runtime textures/programs are restored from the existing GUID/local-ID,
            // preset-path or clipboard-cache references, never from session object IDs.
            void Strip(Newtonsoft.Json.Linq.JToken token)
            {
                if (token is Newtonsoft.Json.Linq.JObject obj)
                    foreach (var property in obj.Properties())
                    {
                        if (property.Value is Newtonsoft.Json.Linq.JObject reference && reference["instanceID"] != null)
                            property.Value = Newtonsoft.Json.Linq.JValue.CreateNull();
                        else Strip(property.Value);
                    }
                else if (token is Newtonsoft.Json.Linq.JArray array) foreach (var item in array) Strip(item);
            }
            Strip(data);
            return data.ToString(Newtonsoft.Json.Formatting.None);
        }

        internal static PaintToolSettings DecodePreferences(string json)
        {
            if (Newtonsoft.Json.Linq.JToken.Parse(json) is not Newtonsoft.Json.Linq.JObject data)
                throw new FormatException("Expected paint settings.");
            WhimTexUserSettings.ValidateGradientPreferences(data);
            var settings = new PaintToolSettings(); JsonUtility.FromJsonOverwrite(json, settings);
            settings.mix ??= new BrushMix(); settings.mix.Normalize();
            settings.dynamics ??= new BrushDynamics(); settings.dynamics.tip = null; settings.dynamics.Normalize();
            settings.smoothing ??= new StrokeSmoothingSettings(); settings.smoothing.Normalize();
            settings.hlslTextureReferences ??= new System.Collections.Generic.List<BrushParameterTextureReference>();
            foreach (var parameter in settings.dynamics.hlslParameters) if (parameter != null) parameter.textureValue = null;
            return settings;
        }

        internal void ResetBrushTip()
        {
            ReleasePresetTip();
            var defaults = new PaintToolSettings();
            dynamics.tip = defaults.dynamics.tip;
            dynamics.source = BrushTipSource.Standard;
            dynamics.hlslCode = BrushTipProgram.DefaultSource;
            dynamics.hlslParameters = new System.Collections.Generic.List<ShaderParameter>();
            hlslTextureReferences = new System.Collections.Generic.List<BrushParameterTextureReference>();
            dynamics.hlslResolution = 512;
            clipboardTipId = string.Empty;
            dynamics.tipChannel = defaults.dynamics.tipChannel;
            dynamics.tipSdf = defaults.dynamics.tipSdf;
            dynamics.proceduralMode = defaults.dynamics.proceduralMode;
            dynamics.tipGradient = defaults.dynamics.tipGradient;
            brushTipGuid = string.Empty;
            brushTipLocalId = 0;
            brushTipPresetPath = string.Empty;
        }

        internal void SetBrushTip(Texture2D texture)
        {
            if (texture == ownedPresetTip && texture != null) return;
            ReleasePresetTip();
            dynamics.tip = texture;
            dynamics.source = BrushTipSource.Standard;
            clipboardTipId = string.Empty;
            brushTipGuid = string.Empty;
            brushTipLocalId = 0;
            brushTipPresetPath = string.Empty;
            RememberBrushTip();
        }

        internal void ApplyPreset(BrushPresetLibrary.Preset preset, Texture2D tip, string path)
        {
            if (preset.dynamics.source == BrushTipSource.HLSL && BrushTipProgram.ReadDynamic(preset.dynamics.hlslCode))
                preset.dynamics.EnsureHlsl();
            ReleasePresetTip();
            mix = preset.mix ?? new BrushMix();
            mix.Normalize();
            brushSize = preset.size;
            brushHardness = preset.hardness;
            brushSpacing = preset.spacing;
            dynamics = preset.dynamics;
            hlslTextureReferences = preset.parameterTextures;
            clipboardTipId=string.Empty;
            if (!dynamics.DynamicTip) dynamics.tip = tip;
            ownedPresetTip = tip;
            brushTipGuid = string.Empty;
            brushTipLocalId = 0;
            brushTipPresetPath = tip != null ? path : string.Empty;
        }

        // Only a successful stroke may replace this button's saved pickup.
        [NonSerialized] internal RenderTexture loadedColor;

        internal void CleanPickup()
        {
            if (loadedColor != null) UnityEngine.Object.DestroyImmediate(loadedColor);
            loadedColor = null;
        }

        internal void StorePickup(RenderTexture ink)
        {
            if (loadedColor == null || !loadedColor.IsCreated())
            {
                CleanPickup();
                loadedColor = new RenderTexture(ink.width, ink.height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
                {
                    name = "WhimTex loaded color", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp
                };
                loadedColor.Create();
            }
            Graphics.CopyTexture(ink, 0, 0, loadedColor, 0, 0);
        }

        internal void ReleasePresetTip()
        {
            CleanPickup();
            dynamics?.ReleaseHlsl();
            tipRestoreFailed=false;
            ReleaseOwnedTip();
        }

        private void ReleaseOwnedTip()
        {
            if (ownedPresetTip == null) return;
            if (dynamics?.tip == ownedPresetTip) dynamics.tip = null;
            UnityEngine.Object.DestroyImmediate(ownedPresetTip);
            ownedPresetTip = null;
        }

        private bool RestorePresetTip()
        {
            try
            {
                BrushPresetLibrary.Load(brushTipPresetPath, out Texture2D tip);
                dynamics.tip = tip;
                ownedPresetTip = tip;
                return tip != null;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Could not restore the preset brush tip: " + exception.Message);
                return false;
            }
        }

        internal void RememberBrushTip()
        {
            // A temporarily unavailable asset must not erase its persistent identity.
            if (dynamics?.tip != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(dynamics.tip, out string guid, out long localId) &&
                !string.IsNullOrEmpty(guid))
            {
                brushTipGuid = guid;
                brushTipLocalId = localId;
            }
        }

        internal bool TryRestoreBrushTip()
        {
            if (dynamics == null || dynamics.HasTip ||
                EditorApplication.isCompiling || EditorApplication.isUpdating) return false;
            if(tipRestoreFailed)return false;
            if(dynamics.source==BrushTipSource.HLSL)
            {
                try { ApplyHlsl(dynamics.hlslCode,dynamics.hlslParameters,dynamics.hlslResolution); return true; }
                catch(Exception error){tipRestoreFailed=true;Debug.LogWarning("Could not restore HLSL brush: "+error.Message);return false;}
            }
            if(!string.IsNullOrEmpty(clipboardTipId))
            {
                Texture2D restored=null;
                try
                {
                    restored=ImageClipboard.DecodeWebImage(File.ReadAllBytes(ClipboardTipPath(clipboardTipId)));
                    dynamics.tip=ownedPresetTip=restored;return true;
                }
                catch(Exception error)
                {
                    if(restored!=null)UnityEngine.Object.DestroyImmediate(restored);
                    tipRestoreFailed=true;Debug.LogWarning("Could not restore clipboard brush: "+error.Message);return false;
                }
            }
            if (!string.IsNullOrEmpty(brushTipPresetPath)) return RestorePresetTip();
            if (string.IsNullOrEmpty(brushTipGuid)) return false;
            string path = AssetDatabase.GUIDToAssetPath(brushTipGuid);
            if (string.IsNullOrEmpty(path)) return false;
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture != null && (brushTipLocalId == 0 || MatchesBrushTip(texture)))
            {
                dynamics.tip = texture;
                return true;
            }
            if (brushTipLocalId != 0)
                foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (asset is Texture2D candidate && MatchesBrushTip(candidate))
                    {
                        dynamics.tip = candidate;
                        return true;
                    }
            return false;
        }

        private bool MatchesBrushTip(Texture2D texture) =>
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(texture, out string guid, out long localId) &&
            guid == brushTipGuid && localId == brushTipLocalId;

        internal void ResetBrushStamps()
        {
            var defaults = new PaintToolSettings();
            dynamics.randomAlgorithm = defaults.dynamics.randomAlgorithm;
            dynamics.scatter = defaults.dynamics.scatter;
            dynamics.scatterBias = defaults.dynamics.scatterBias;
            dynamics.sizeJitter = defaults.dynamics.sizeJitter;
            dynamics.angleJitter = defaults.dynamics.angleJitter;
            dynamics.angleOffset = defaults.dynamics.angleOffset;
            dynamics.rotationMode = defaults.dynamics.rotationMode;
            dynamics.flipX = defaults.dynamics.flipX;
            dynamics.flipY = defaults.dynamics.flipY;
        }

        internal void ResetBrushColor()
        {
            dynamics.ResetTint();
            dynamics.blend = BlendMode.Normal;
            dynamics.blendApplication = BrushBlendApplication.Stroke;
        }

        internal PaintStrokeParameters GetStrokeParameters(bool erase, Color? colorOverride = null)
            => GetScaledStrokeParameters(erase, colorOverride, 1f);

        internal PaintStrokeParameters GetScaledStrokeParameters(bool erase, Color? colorOverride, float pixelScale)
        {
            return new PaintStrokeParameters(colorOverride ?? brushColor, brushSize, brushHardness, brushSpacing, erase,
                dynamics: dynamics, standardColorInputs: !WhimTexColorInputs.Hdr, pixelScale: pixelScale)
                .WithWriteProtection(dynamics.writeChannels);
        }

        internal PaintStrokeParameters GetPencilParameters(bool erase, Color? colorOverride = null)
            => GetScaledPencilParameters(erase, colorOverride, 1f);

        internal PaintStrokeParameters GetScaledPencilParameters(bool erase, Color? colorOverride, float pixelScale)
        {
            return new PaintStrokeParameters(colorOverride ?? brushColor, pencilSize, 1f, 0f, erase, true, pencilShape, pixelScale: pixelScale)
                .WithWriteProtection(dynamics.writeChannels);
        }

        internal void SwapBrushColors()
        {
            Color previous = brushColor;
            brushColor = secondaryBrushColor;
            secondaryBrushColor = previous;
        }
    }
}
