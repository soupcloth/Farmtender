using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 펍 실내의 빛 번짐(Bloom) 설정. 'Setup Test Scene'이 조명을 만들 때 호출한다 (TestSceneSetupTool.Lighting.cs).
///  - Bloom 프로필 에셋(Assets/Settings/BarBloomProfile.asset)을 만들거나 값을 다시 맞춘다.
///  - 씬에 Global Volume을 만들고, 구역 조명 컨트롤러가 펍 안에서만 켜도록 연결한다.
///  - 메인 카메라의 후처리(Post Processing)를 켠다 (꺼져 있으면 Bloom이 적용되지 않는다).
/// 예전에 있던 'Tools > Setup Bar Lighting' 메뉴들은 쓰지 않아서 없앴다.
/// </summary>
public static class BarLightingSetupTool
{
    private const string VolumeName = "Bar Global Volume";
    private const string ProfileFolder = "Assets/Settings";
    private const string ProfilePath = ProfileFolder + "/BarBloomProfile.asset";

    // ── 초기값 (조절하려면 여기 숫자를 바꾼다) ──
    // 은은한 빛 번짐: 강도는 낮추고 Scatter(퍼짐)를 넓게 잡아 안개처럼 부드럽게 퍼지게 한다
    private const float BloomIntensity = 0.5f;
    private const float BloomThreshold = 0.8f;
    private const float BloomScatter = 0.95f;
    private static readonly Color BloomTint = new Color(1f, 0.9f, 0.75f);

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
        AreaLightingController controller = Object.FindAnyObjectByType<AreaLightingController>();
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

    private static GameObject FindOrCreate(string objectName)
    {
        GameObject obj = GameObject.Find(objectName);
        if (obj != null) return obj;

        obj = new GameObject(objectName);
        Undo.RegisterCreatedObjectUndo(obj, "Create " + objectName);
        return obj;
    }
}
