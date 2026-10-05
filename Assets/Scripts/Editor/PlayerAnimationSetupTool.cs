using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>
/// 메뉴 'Tools > Farmtender > Setup Player Animation'.
/// 라쿤 걷기 스프라이트 시트(Multiple)를 32x32 그리드로 슬라이스하고,
/// 애니메이션 클립/애니메이터 컨트롤러를 만든다. 이미 있으면 갱신한다(여러 번 실행해도 안전).
/// 'Setup Test Scene'이 Player를 만들 때도 EnsurePlayerAnimation()을 호출해 Animator를 연결한다.
/// </summary>
public static class PlayerAnimationSetupTool
{
    public const string SheetPath = "Assets/Sprites/Characters/Racoon_walking_down-sheet.png";
    public const string IdleSpritePath = "Assets/Sprites/Characters/_Pose_Racoon_idle.png";

    public const string AnimFolder = "Assets/Animations";
    public const string WalkClipPath = AnimFolder + "/Raccoon_Walk_Down.anim";
    public const string IdleClipPath = AnimFolder + "/Raccoon_Idle_Down.anim";
    public const string ControllerPath = AnimFolder + "/Raccoon_AnimatorController.controller";

    private const int CellSize = 32;
    private const int PixelsPerUnit = 16;
    private const float WalkFps = 10f; // 걷기 기준 프레임레이트: 4프레임 한 바퀴 0.4초 (달리기는 Animator 속도 배율로 더 빠르게)

    [MenuItem("Tools/Farmtender/Setup Player Animation")]
    public static void SetupPlayerAnimation()
    {
        if (EnsurePlayerAnimation(out RuntimeAnimatorController controller, out Sprite firstFrame))
        {
            Debug.Log($"플레이어 애니메이션 세팅 완료! 컨트롤러: {ControllerPath}", controller);
            Selection.activeObject = controller;
        }
    }

    /// <summary>
    /// 시트 슬라이스 → 클립 생성 → 컨트롤러 생성까지 한 번에 수행한다. 시트가 없으면 false.
    /// </summary>
    public static bool EnsurePlayerAnimation(out RuntimeAnimatorController controller, out Sprite firstFrame)
    {
        controller = null;
        firstFrame = null;

        if (!File.Exists(SheetPath))
        {
            Debug.LogWarning($"[PlayerAnimationSetupTool] 스프라이트 시트를 찾을 수 없습니다: {SheetPath}");
            return false;
        }

        Sprite[] walkFrames = SliceWalkSheet();
        if (walkFrames == null || walkFrames.Length == 0) return false;
        firstFrame = walkFrames[0];

        EnsureFolder(AnimFolder);

        AnimationClip walkClip = CreateOrUpdateClip(WalkClipPath, walkFrames, WalkFps, true);

        // 대기 클립: 기존 포즈 이미지가 있으면 그것을, 없으면 걷기 첫 프레임
        // (새로 넣은 PNG는 임포트 기본값(100 PPU, 중앙 피벗)이므로 걷기 시트와 같은 설정으로 맞춘 뒤 사용)
        Sprite idleSprite = TestSceneSetupTool.LoadPixelSprite(IdleSpritePath, PixelsPerUnit, pivotBottom: true);
        if (idleSprite == null) idleSprite = walkFrames[0];
        AnimationClip idleClip = CreateOrUpdateClip(IdleClipPath, new[] { idleSprite }, WalkFps, true);

        controller = BuildController(idleClip, walkClip);
        AssetDatabase.SaveAssets();
        return controller != null;
    }

    // ═══════════════════════════════════════════════════════════
    //  스프라이트 시트 임포트 + 슬라이스
    // ═══════════════════════════════════════════════════════════

    private static Sprite[] SliceWalkSheet()
    {
        AssetDatabase.ImportAsset(SheetPath, ImportAssetOptions.ForceUpdate);
        TextureImporter importer = AssetImporter.GetAtPath(SheetPath) as TextureImporter;
        if (importer == null) return null;

        // 1) 텍스처 임포트 설정
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = PixelsPerUnit;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();

        // 2) 이미지 크기 읽기 (임포트된 텍스처가 아니라 원본 파일 기준)
        int width, height;
        Texture2D probe = new Texture2D(2, 2);
        try
        {
            probe.LoadImage(File.ReadAllBytes(SheetPath));
            width = probe.width;
            height = probe.height;
        }
        finally
        {
            Object.DestroyImmediate(probe);
        }

        int columns = width / CellSize;
        int rows = height / CellSize;
        if (columns == 0 || rows == 0)
        {
            Debug.LogError($"[PlayerAnimationSetupTool] 시트 크기({width}x{height})가 {CellSize}px 셀보다 작습니다.");
            return null;
        }

        // 3) 32x32 그리드로 슬라이스 (Pivot: Bottom Center = 발바닥). 왼쪽 위에서 오른쪽 아래 순서로 번호.
        SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();

        // 다시 실행해도 스프라이트 ID가 바뀌지 않게(애니메이션 클립 참조 유지) 같은 이름은 기존 ID를 재사용
        Dictionary<string, GUID> existingIds = provider.GetSpriteRects()
            .ToDictionary(r => r.name, r => r.spriteID);

        List<SpriteRect> rects = new List<SpriteRect>();
        int index = 0;
        for (int row = rows - 1; row >= 0; row--) // 텍스처는 아래가 y=0이므로 윗줄부터
        {
            for (int col = 0; col < columns; col++)
            {
                string spriteName = $"Racoon_walk_down_{index}";
                rects.Add(new SpriteRect
                {
                    name = spriteName,
                    rect = new Rect(col * CellSize, row * CellSize, CellSize, CellSize),
                    alignment = SpriteAlignment.BottomCenter,
                    pivot = new Vector2(0.5f, 0f),
                    spriteID = existingIds.TryGetValue(spriteName, out GUID id) ? id : GUID.Generate()
                });
                index++;
            }
        }

        provider.SetSpriteRects(rects.ToArray());
        provider.Apply();
        importer.SaveAndReimport();

        // 4) 슬라이스된 스프라이트 로드 (이름의 번호 순)
        return AssetDatabase.LoadAllAssetRepresentationsAtPath(SheetPath)
            .OfType<Sprite>()
            .OrderBy(s => ExtractIndex(s.name))
            .ToArray();
    }

    private static int ExtractIndex(string spriteName)
    {
        int underscore = spriteName.LastIndexOf('_');
        return underscore >= 0 && int.TryParse(spriteName.Substring(underscore + 1), out int n) ? n : 0;
    }

    // ═══════════════════════════════════════════════════════════
    //  애니메이션 클립 / 컨트롤러
    // ═══════════════════════════════════════════════════════════

    private static AnimationClip CreateOrUpdateClip(string path, Sprite[] frames, float fps, bool loop)
    {
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null)
        {
            clip = new AnimationClip();
            AssetDatabase.CreateAsset(clip, path);
        }

        clip.frameRate = fps;

        // 프레임마다 1/fps 간격으로 SpriteRenderer.sprite 키를 찍는다.
        // 마지막 프레임도 같은 시간만큼 보이도록 끝에 같은 스프라이트로 한 번 더 키를 찍는다.
        ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[frames.Length + 1];
        for (int i = 0; i < frames.Length; i++)
        {
            keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = frames[i] };
        }
        keys[frames.Length] = new ObjectReferenceKeyframe { time = frames.Length / fps, value = frames[frames.Length - 1] };

        EditorCurveBinding binding = new EditorCurveBinding
        {
            type = typeof(SpriteRenderer),
            path = string.Empty,
            propertyName = "m_Sprite"
        };
        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        EditorUtility.SetDirty(clip);
        return clip;
    }

    private static RuntimeAnimatorController BuildController(AnimationClip idleClip, AnimationClip walkClip)
    {
        // 이미 있는 컨트롤러는 새로 만들지 않고 필요한 부분만 채운다.
        // (매번 다시 만들면 내부 fileID가 바뀌어 같은 내용인데도 git 변경/충돌이 생긴다)
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        bool created = controller == null;
        if (created) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

        EnsureParameter(controller, "MoveX", AnimatorControllerParameterType.Float, 0f);
        EnsureParameter(controller, "MoveY", AnimatorControllerParameterType.Float, 0f);
        EnsureParameter(controller, "IsMoving", AnimatorControllerParameterType.Bool, 0f);
        // 걷기/달리기 재생 속도 배율 (걷기 1, 달리기는 PlayerController가 더 큰 값을 전달)
        EnsureParameter(controller, "AnimSpeed", AnimatorControllerParameterType.Float, 1f);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        // 지금은 정면(아래) 걷기만 있다. 다른 방향 시트가 생기면 Walk_Down을 MoveX/MoveY 4방향 Blend Tree로 바꾸면 된다.
        AnimatorState idle = FindOrAddState(sm, "Idle_Down");
        SetMotionIfChanged(idle, idleClip);

        AnimatorState walk = FindOrAddState(sm, "Walk_Down");
        SetMotionIfChanged(walk, walkClip);
        if (!walk.speedParameterActive) walk.speedParameterActive = true;
        if (walk.speedParameter != "AnimSpeed") walk.speedParameter = "AnimSpeed";

        if (sm.defaultState != idle) sm.defaultState = idle;

        EnsureTransition(idle, walk, AnimatorConditionMode.If);
        EnsureTransition(walk, idle, AnimatorConditionMode.IfNot);

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static void EnsureParameter(AnimatorController controller, string name, AnimatorControllerParameterType type, float defaultFloat)
    {
        if (controller.parameters.Any(p => p.name == name)) return;

        controller.AddParameter(new AnimatorControllerParameter { name = name, type = type, defaultFloat = defaultFloat });
    }

    private static AnimatorState FindOrAddState(AnimatorStateMachine sm, string stateName)
    {
        foreach (ChildAnimatorState child in sm.states)
            if (child.state.name == stateName) return child.state;

        return sm.AddState(stateName);
    }

    // 같은 값을 다시 대입해도 에셋이 바뀐 것으로 취급되지 않게 다를 때만 대입한다
    private static void SetMotionIfChanged(AnimatorState state, Motion motion)
    {
        if (state.motion != motion) state.motion = motion;
    }

    private static void EnsureTransition(AnimatorState from, AnimatorState to, AnimatorConditionMode mode)
    {
        foreach (AnimatorStateTransition existing in from.transitions)
            if (existing.destinationState == to) return;

        AnimatorStateTransition transition = from.AddTransition(to);
        transition.hasExitTime = false;
        transition.duration = 0f;
        transition.AddCondition(mode, 0f, "IsMoving");
    }

    private static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath)) return;

        string[] parts = folderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}
