using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>
/// 플레이어 애니메이션 준비 (메뉴는 없고, 'Setup Test Scene'이 호출한다).
/// 라쿤 걷기 스프라이트 시트(Multiple)를 32x32 그리드로 슬라이스하고,
/// (정면 = 아래, 옆 = 오른쪽 기준. 왼쪽은 PlayerController가 SpriteRenderer.flipX로 뒤집는다)
/// 애니메이션 클립/애니메이터 컨트롤러를 만든다. 이미 있으면 갱신한다(여러 번 실행해도 안전).
/// 'Setup Test Scene'이 Player를 만들 때도 EnsurePlayerAnimation()을 호출해 Animator를 연결한다.
/// </summary>
public static class PlayerAnimationSetupTool
{
    public const string SheetPath = "Assets/Sprites/Characters/Racoon_walking_down-sheet.png";
    public const string IdleSpritePath = "Assets/Sprites/Characters/_Pose_Racoon_idle.png";
    public const string SideSheetPath = "Assets/Sprites/Characters/_Pose_Racoon_sidewalking.png";
    public const string SideIdleSpritePath = "Assets/Sprites/Characters/_Pose_Racoon_sideidle.png";

    public const string AnimFolder = "Assets/Animations";
    public const string WalkClipPath = AnimFolder + "/Raccoon_Walk_Down.anim";
    public const string IdleClipPath = AnimFolder + "/Raccoon_Idle_Down.anim";
    public const string SideWalkClipPath = AnimFolder + "/Raccoon_Walk_Side.anim";
    public const string SideIdleClipPath = AnimFolder + "/Raccoon_Idle_Side.anim";
    public const string ControllerPath = AnimFolder + "/Raccoon_AnimatorController.controller";

    private const int CellSize = 32;
    private const int PixelsPerUnit = 16;
    private const float WalkFps = 10f; // 걷기 기준 프레임레이트: 4프레임 한 바퀴 0.4초 (달리기는 Animator 속도 배율로 더 빠르게)
    private const float SideWalkFps = 6f; // 옆 걷기는 몸이 앞뒤로 크게 움직여 느리게: 한 바퀴 약 0.67초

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

        Sprite[] walkFrames = SliceWalkSheet(SheetPath, "Racoon_walk_down");
        if (walkFrames == null || walkFrames.Length == 0) return false;
        firstFrame = walkFrames[0];

        EnsureFolder(AnimFolder);

        AnimationClip walkClip = CreateOrUpdateClip(WalkClipPath, walkFrames, WalkFps, true);

        // 대기 클립: 기존 포즈 이미지가 있으면 그것을, 없으면 걷기 첫 프레임
        // (새로 넣은 PNG는 임포트 기본값(100 PPU, 중앙 피벗)이므로 걷기 시트와 같은 설정으로 맞춘 뒤 사용)
        Sprite idleSprite = TestSceneSetupTool.LoadPixelSprite(IdleSpritePath, PixelsPerUnit, pivotBottom: true);
        if (idleSprite == null) idleSprite = walkFrames[0];
        AnimationClip idleClip = CreateOrUpdateClip(IdleClipPath, new[] { idleSprite }, WalkFps, true);

        // 옆(오른쪽) 걷기/대기: 시트가 없으면 옆 상태 없이 정면만 쓴다
        AnimationClip sideWalkClip = null;
        AnimationClip sideIdleClip = null;
        Sprite[] sideFrames = File.Exists(SideSheetPath) ? SliceWalkSheet(SideSheetPath, "Racoon_walk_side") : null;
        if (sideFrames != null && sideFrames.Length > 0)
        {
            sideWalkClip = CreateOrUpdateClip(SideWalkClipPath, sideFrames, SideWalkFps, true);
            Sprite sideIdleSprite = TestSceneSetupTool.LoadPixelSprite(SideIdleSpritePath, PixelsPerUnit, pivotBottom: true);
            if (sideIdleSprite == null) sideIdleSprite = sideFrames[0];
            sideIdleClip = CreateOrUpdateClip(SideIdleClipPath, new[] { sideIdleSprite }, WalkFps, true);
        }
        else
        {
            Debug.LogWarning($"[PlayerAnimationSetupTool] 옆 걷기 시트가 없어 정면 애니메이션만 씁니다: {SideSheetPath}");
        }

        controller = BuildController(idleClip, walkClip, sideIdleClip, sideWalkClip);
        AssetDatabase.SaveAssets();
        return controller != null;
    }

    // ═══════════════════════════════════════════════════════════
    //  스프라이트 시트 임포트 + 슬라이스
    // ═══════════════════════════════════════════════════════════

    private static Sprite[] SliceWalkSheet(string sheetPath, string spritePrefix)
    {
        AssetDatabase.ImportAsset(sheetPath, ImportAssetOptions.ForceUpdate);
        TextureImporter importer = AssetImporter.GetAtPath(sheetPath) as TextureImporter;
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
            probe.LoadImage(File.ReadAllBytes(sheetPath));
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
                string spriteName = $"{spritePrefix}_{index}";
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
        return AssetDatabase.LoadAllAssetRepresentationsAtPath(sheetPath)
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
        // 스프라이트 클립은 Unity가 마지막 키 뒤에 한 프레임 길이를 붙이므로 끝에 키를 더 찍지 않는다
        // (더 찍으면 마지막 프레임만 두 배로 오래 보인다).
        ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[frames.Length];
        for (int i = 0; i < frames.Length; i++)
        {
            keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = frames[i] };
        }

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

    // 애니메이터 Facing 값 (PlayerController와 같은 번호를 쓴다)
    public const int FacingDown = 0;
    public const int FacingSide = 1;

    private static RuntimeAnimatorController BuildController(AnimationClip idleClip, AnimationClip walkClip,
        AnimationClip sideIdleClip, AnimationClip sideWalkClip)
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
        // 바라보는 쪽: 0 정면(아래), 1 옆. 위쪽 시트가 생기면 2를 더한다.
        EnsureParameter(controller, "Facing", AnimatorControllerParameterType.Int, 0f);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        bool hasSide = sideIdleClip != null && sideWalkClip != null;

        AnimatorState idle = FindOrAddState(sm, "Idle_Down");
        SetMotionIfChanged(idle, idleClip);

        AnimatorState walk = FindOrAddState(sm, "Walk_Down");
        SetMotionIfChanged(walk, walkClip);
        EnsureSpeedParameter(walk);

        if (sm.defaultState != idle) sm.defaultState = idle;

        // 예전에는 Idle_Down ↔ Walk_Down을 IsMoving만으로 오갔다. 이제는 Any State에서
        // (움직임, 방향) 조합마다 한 상태로 바로 가므로 예전 연결은 지운다.
        RemoveStateTransitions(idle);
        RemoveStateTransitions(walk);

        // 옆 시트가 없으면 방향 조건 없이 정면 상태만 쓴다
        int downFacing = hasSide ? FacingDown : -1;
        EnsureAnyStateTransition(sm, idle, false, downFacing);
        EnsureAnyStateTransition(sm, walk, true, downFacing);

        if (hasSide)
        {
            AnimatorState sideIdle = FindOrAddState(sm, "Idle_Side");
            SetMotionIfChanged(sideIdle, sideIdleClip);

            AnimatorState sideWalk = FindOrAddState(sm, "Walk_Side");
            SetMotionIfChanged(sideWalk, sideWalkClip);
            EnsureSpeedParameter(sideWalk);

            EnsureAnyStateTransition(sm, sideIdle, false, FacingSide);
            EnsureAnyStateTransition(sm, sideWalk, true, FacingSide);
        }

        EditorUtility.SetDirty(controller);
        return controller;
    }

    // 걷기 상태는 AnimSpeed로 재생 속도를 바꾼다 (달리기 = 같은 클립을 더 빠르게)
    private static void EnsureSpeedParameter(AnimatorState state)
    {
        if (!state.speedParameterActive) state.speedParameterActive = true;
        if (state.speedParameter != "AnimSpeed") state.speedParameter = "AnimSpeed";
    }

    private static void RemoveStateTransitions(AnimatorState state)
    {
        foreach (AnimatorStateTransition transition in state.transitions.ToArray())
            state.RemoveTransition(transition);
    }

    /// <summary>
    /// Any State → to 연결을 하나 두고 조건을 (IsMoving, Facing)으로 맞춘다. facing이 음수면 방향 조건을 걸지 않는다.
    /// 같은 상태로 다시 들어가지 않게 해서, 조건이 계속 참이어도 클립이 처음부터 다시 재생되지 않는다.
    /// </summary>
    private static void EnsureAnyStateTransition(AnimatorStateMachine sm, AnimatorState to, bool moving, int facing)
    {
        List<AnimatorCondition> wanted = new List<AnimatorCondition>
        {
            new AnimatorCondition { mode = moving ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, parameter = "IsMoving", threshold = 0f }
        };
        if (facing >= 0)
            wanted.Add(new AnimatorCondition { mode = AnimatorConditionMode.Equals, parameter = "Facing", threshold = facing });

        AnimatorStateTransition transition = sm.anyStateTransitions.FirstOrDefault(t => t.destinationState == to);
        if (transition == null) transition = sm.AddAnyStateTransition(to);

        if (transition.hasExitTime) transition.hasExitTime = false;
        if (transition.duration != 0f) transition.duration = 0f;
        if (transition.canTransitionToSelf) transition.canTransitionToSelf = false;
        if (!SameConditions(transition.conditions, wanted)) transition.conditions = wanted.ToArray();
    }

    private static bool SameConditions(AnimatorCondition[] current, List<AnimatorCondition> wanted)
    {
        if (current.Length != wanted.Count) return false;
        for (int i = 0; i < current.Length; i++)
        {
            if (current[i].mode != wanted[i].mode || current[i].parameter != wanted[i].parameter
                || !Mathf.Approximately(current[i].threshold, wanted[i].threshold))
                return false;
        }
        return true;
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
