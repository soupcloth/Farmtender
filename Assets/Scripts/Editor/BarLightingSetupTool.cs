using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 메뉴 'Tools > Setup Bar Lighting': 바(Pub) 실내의 분위기 있는 조명 환경을 클릭 한 번으로 만든다.
///  1) Global Light 2D  : 어두운 남보라 톤, 낮은 세기 → 끈적하고 어두운 베이스
//                         (씬에 AreaLightingController가 이미 있으면 그쪽이 펍 안 분위기를 담당하므로 만들지 않는다)
///  2) Global Volume    : Bloom 오버라이드(네온이 번지도록) + 메인 카메라의 후처리 켜기
///  3) Point Light 2D   : 바 카운터/테이블을 비추는 따뜻한 주황색 샘플 조명 1개 (+ NeonLightFlicker 붙임)
/// 이미 만들어져 있으면 새로 만들지 않고 값만 다시 맞춘다(여러 번 눌러도 안전).
///
/// [중요] 스프라이트가 빛에 반응하려면 머티리얼이 'Sprite-Lit-Default'여야 한다.
/// 'Sprites/Default'(Unlit) 머티리얼을 쓰는 스프라이트는 빛과 상관없이 항상 같은 밝기로 보인다.
/// 이 툴은 씬에서 Lit이 아닌 스프라이트를 찾아 개수를 콘솔에 알려 주고, 변환 메뉴
/// 'Tools > Setup Bar Lighting - Convert Sprites To Lit'를 함께 제공한다.
///
/// 참고: 'Setup Test Scene'이 만드는 TestScene은 실행할 때마다 다시 만들어지므로, 이 툴로 만든 조명은
/// 그때 사라진다. 씬을 다시 만든 뒤에는 이 메뉴를 한 번 더 누른다.
/// </summary>
public static class BarLightingSetupTool
{
    private const string GlobalLightName = "Bar Global Light 2D";
    private const string VolumeName = "Bar Global Volume";
    private const string PointLightName = "Bar Sample Point Light 2D";
    private const string ProfileFolder = "Assets/Settings";
    private const string ProfilePath = ProfileFolder + "/BarBloomProfile.asset";
    private const string LitShaderName = "Universal Render Pipeline/2D/Sprite-Lit-Default";

    // ── 초기값 (조절하려면 여기 숫자를 바꾼다) ──
    private static readonly Color GlobalColor = new Color(20f / 255f, 25f / 255f, 40f / 255f);   // 새벽녘의 짙은 남색 (TestSceneSetupTool.Lighting.cs의 펍 분위기와 같은 값)
    private const float GlobalIntensity = 1f;
    // 은은한 빛 번짐: 강도는 낮추고 Scatter(퍼짐)를 넓게 잡아 안개처럼 부드럽게 퍼지게 한다
    private const float BloomIntensity = 0.5f;
    private const float BloomThreshold = 0.8f;
    private const float BloomScatter = 0.95f;
    private static readonly Color BloomTint = new Color(1f, 0.9f, 0.75f);
    private static readonly Color WarmOrange = new Color(1f, 0.55f, 0.18f);

    [MenuItem("Tools/Setup Bar Lighting")]
    public static void SetupBarLighting()
    {
        SetupGlobalLight();
        SetupBloomVolume();
        SetupSamplePointLight();
        EnableCameraPostProcessing();
        ReportUnlitSprites();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[BarLighting] 조명 세팅 완료: Global Light 2D, Bloom Volume, 샘플 Point Light 2D. " +
                  "스프라이트가 빛에 반응하려면 머티리얼이 Sprite-Lit-Default여야 합니다 " +
                  "(Tools > Setup Bar Lighting - Convert Sprites To Lit 로 한 번에 바꿀 수 있습니다).");
    }

    // ═══════════════════════════════════════════════════════════
    //  1) Global Light 2D
    // ═══════════════════════════════════════════════════════════

    private static void SetupGlobalLight()
    {
        // 펍 안 분위기(남보라 + 낮은 세기)는 AreaLightingController가 구역별로 적용한다.
        // 여기서 전역 조명을 또 만들면 밝기가 더해져 야외까지 어두워지므로 건너뛴다.
        if (Object.FindFirstObjectByType<AreaLightingController>() != null)
        {
            Debug.Log("[BarLighting] 씬에 AreaLightingController가 있어 전역 조명은 새로 만들지 않았습니다 " +
                      "(펍 안에서만 남보라 분위기가 적용됩니다).");
            return;
        }

        GameObject obj = FindOrCreate(GlobalLightName);
        Light2D light = obj.GetComponent<Light2D>();
        if (light == null) light = Undo.AddComponent<Light2D>(obj);

        light.lightType = Light2D.LightType.Global;
        light.color = GlobalColor;
        light.intensity = GlobalIntensity;
        EditorUtility.SetDirty(light);

        // 이미 씬에 다른 Global Light 2D가 있으면 밝기가 겹친다는 것을 알려 준다
        foreach (Light2D other in Object.FindObjectsByType<Light2D>())
        {
            if (other != light && other.lightType == Light2D.LightType.Global)
            {
                Debug.LogWarning($"[BarLighting] 씬에 다른 Global Light 2D('{other.name}', 세기 {other.intensity:0.##})가 있습니다. " +
                                 "전역 조명은 서로 더해지므로, 바 분위기를 원하면 그쪽 세기를 낮추거나 끄세요.");
            }
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  2) Global Volume (Bloom)
    // ═══════════════════════════════════════════════════════════

    internal static void SetupBloomVolume()
    {
        VolumeProfile profile = LoadOrCreateProfile();

        // Bloom 오버라이드: 프로필 에셋에 서브 에셋으로 붙인다
        if (!profile.TryGet(out Bloom bloom))
        {
            bloom = profile.Add<Bloom>(false);
            bloom.name = "Bloom";
            AssetDatabase.AddObjectToAsset(bloom, profile);
        }

        bloom.active = true;
        bloom.intensity.Override(BloomIntensity);
        bloom.threshold.Override(BloomThreshold);
        bloom.scatter.Override(BloomScatter);
        bloom.tint.Override(BloomTint);
        bloom.highQualityFiltering.Override(true);

        EditorUtility.SetDirty(bloom);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        GameObject obj = FindOrCreate(VolumeName);
        Volume volume = obj.GetComponent<Volume>();
        if (volume == null) volume = Undo.AddComponent<Volume>(obj);
        volume.isGlobal = true;
        volume.priority = 10f;
        volume.weight = 1f;
        volume.sharedProfile = profile;
        EditorUtility.SetDirty(volume);

        // 구역 컨트롤러가 있으면 Bloom을 펍 안에서만 켜도록 연결한다 (야외에서는 번지지 않게)
        AreaLightingController controller = Object.FindFirstObjectByType<AreaLightingController>();
        if (controller != null)
        {
            controller.SetBloomVolume(volume);
            EditorUtility.SetDirty(controller);
        }
    }

    private static VolumeProfile LoadOrCreateProfile()
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        if (profile != null) return profile;

        if (!AssetDatabase.IsValidFolder(ProfileFolder)) AssetDatabase.CreateFolder("Assets", "Settings");
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, ProfilePath);
        return profile;
    }

    // ═══════════════════════════════════════════════════════════
    //  3) 샘플 Point Light 2D
    // ═══════════════════════════════════════════════════════════

    private static void SetupSamplePointLight()
    {
        bool created = GameObject.Find(PointLightName) == null;
        GameObject obj = FindOrCreate(PointLightName);

        // 처음 만들 때만 씬 중앙(보고 있는 위치)에 둔다. 다시 눌렀을 때 옮겨 둔 위치를 덮어쓰지 않는다
        if (created)
        {
            SceneView view = SceneView.lastActiveSceneView;
            Vector3 position = view != null ? view.pivot : Vector3.zero;
            position.z = 0f;
            obj.transform.position = position;
        }

        Light2D light = obj.GetComponent<Light2D>();
        if (light == null) light = Undo.AddComponent<Light2D>(obj);
        light.lightType = Light2D.LightType.Point;
        light.color = WarmOrange;
        light.intensity = 1.1f;
        light.pointLightOuterRadius = 5f;
        light.pointLightInnerRadius = 0.8f;
        light.falloffIntensity = 0.6f;
        EditorUtility.SetDirty(light);

        // 네온/고장 난 조명 효과 (런타임에서 흔들리고 가끔 꺼졌다 켜진다)
        if (obj.GetComponent<NeonLightFlicker>() == null) Undo.AddComponent<NeonLightFlicker>(obj);
    }

    // ═══════════════════════════════════════════════════════════
    //  카메라 후처리 + Unlit 스프라이트 점검/변환
    // ═══════════════════════════════════════════════════════════

    // 볼륨(Bloom)은 카메라의 Post Processing이 켜져 있어야 적용된다
    internal static void EnableCameraPostProcessing()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            Debug.LogWarning("[BarLighting] Main Camera를 찾지 못해 후처리(Post Processing)를 켜지 못했습니다. " +
                             "카메라의 Rendering > Post Processing를 직접 켜세요.");
            return;
        }

        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        if (!data.renderPostProcessing)
        {
            Undo.RecordObject(data, "Enable Post Processing");
            data.renderPostProcessing = true;
            EditorUtility.SetDirty(data);
        }
    }

    private static void ReportUnlitSprites()
    {
        int unlit = CountUnlitSprites();
        if (unlit > 0)
        {
            Debug.LogWarning($"[BarLighting] Lit이 아닌 머티리얼을 쓰는 스프라이트가 {unlit}개 있습니다. " +
                             "이 스프라이트들은 빛에 반응하지 않고 항상 같은 밝기로 보입니다. " +
                             "머티리얼을 Sprite-Lit-Default로 바꾸세요 (Tools > Setup Bar Lighting - Convert Sprites To Lit).");
        }
    }

    private static int CountUnlitSprites()
    {
        int count = 0;
        foreach (SpriteRenderer sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include))
        {
            if (!IsLit(sr.sharedMaterial)) count++;
        }
        return count;
    }

    private static bool IsLit(Material material)
    {
        return material != null && material.shader != null && material.shader.name.Contains("Lit");
    }

    [MenuItem("Tools/Setup Bar Lighting - Convert Sprites To Lit")]
    public static void ConvertSceneSpritesToLit()
    {
        Shader litShader = Shader.Find(LitShaderName);
        if (litShader == null)
        {
            Debug.LogError($"[BarLighting] '{LitShaderName}' 셰이더를 찾지 못했습니다. URP 2D가 설치되어 있는지 확인하세요.");
            return;
        }

        // Project에 Lit 머티리얼 에셋을 한 번만 만들어 모든 스프라이트가 공유한다
        const string materialPath = ProfileFolder + "/Sprite-Lit-Shared.mat";
        Material litMaterial = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (litMaterial == null)
        {
            if (!AssetDatabase.IsValidFolder(ProfileFolder)) AssetDatabase.CreateFolder("Assets", "Settings");
            litMaterial = new Material(litShader) { name = "Sprite-Lit-Shared" };
            AssetDatabase.CreateAsset(litMaterial, materialPath);
        }

        int converted = 0;
        foreach (SpriteRenderer sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include))
        {
            if (IsLit(sr.sharedMaterial)) continue;
            Undo.RecordObject(sr, "Convert To Lit");
            sr.sharedMaterial = litMaterial;
            EditorUtility.SetDirty(sr);
            converted++;
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"[BarLighting] 스프라이트 {converted}개의 머티리얼을 Sprite-Lit-Default로 바꿨습니다.");
    }

    // ═══════════════════════════════════════════════════════════

    private static GameObject FindOrCreate(string objectName)
    {
        GameObject obj = GameObject.Find(objectName);
        if (obj != null) return obj;

        obj = new GameObject(objectName);
        Undo.RegisterCreatedObjectUndo(obj, "Create " + objectName);
        return obj;
    }
}
