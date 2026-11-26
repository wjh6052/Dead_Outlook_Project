using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Experimental.Animations;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

// 상체 보정 — (걷기 자세 - 기준 자세)를 Upper Body 자세에 더해 허리 · 가슴에 적용
// AM_UpperBody의 Body는 꺼 둠 — 허리 · 가슴은 이 스크립트가 계산
[Serializable]
public sealed class PlayerUpperBodyBlend
{
    [Tooltip("걷기의 허리 · 가슴 움직임을 상체 자세에 더하는 비율입니다. 1은 걷기 움직임 전체, 0은 상체 자세를 고정합니다.")]
    [SerializeField, Range(0f, 1f)] private float WalkMotion = 1f;

    private const string IdleClipName       = "Idle";            // 일반 이동의 기준 자세
    private const string AimClipName        = "KnifeReady_GPT";  // 조준 걷기의 기준 자세
    private const string TwoHandAimClipName = "AttackReady_GPT"; // 양손 조준 대기의 기준 자세

    private static readonly int EmptyState      = Animator.StringToHash("Empty");           // 동작이 없는 상태
    private static readonly int AimMoveState    = Animator.StringToHash("Aim Move Tree");   // 조준 이동 상태
    private static readonly int SpeedType       = Animator.StringToHash("SpeedType");       // 0 대기 · 1 걷기 · 2 달리기
    private static readonly int WeaponMeleeType = Animator.StringToHash("WeaponMeleeType"); // 근접 무기 종류

    private PlayableGraph           Graph;          // 보정 전용 그래프
    private AnimationScriptPlayable Blend;          // 허리 · 가슴 계산 작업
    private AnimationMixerPlayable  OverlayMixer;   // 재생 중인 Upper Body 클립 (현재 · 다음)
    private AnimationMixerPlayable  MoveMixer;      // 지금 이동의 기준 자세 (대기 · 조준 · 양손 조준)
    private AnimationMixerPlayable  StandMixer;     // 이 무기로 서 있을 때의 기준 자세 (대기 · 조준 · 양손 조준)
    private NativeArray<TransformStreamHandle> TorsoBones;   // 척추 → 가슴 순서
    private NativeArray<Quaternion>            TorsoTargets; // 이번 프레임 목표 회전
    private bool IsBindFailed; // 기준 자세를 찾지 못해 보정을 껐는지

    private readonly AnimationClip[]         OverlayClips     = new AnimationClip[2];         // 믹서 칸에 연결된 클립
    private readonly AnimationClipPlayable[] OverlayPlayables = new AnimationClipPlayable[2]; // 믹서 칸에 연결된 재생 노드
    private readonly Dictionary<AnimationClip, AnimationClipPlayable>[] SlotPlayables =       // 칸별 클립 재생 노드
    {
        new Dictionary<AnimationClip, AnimationClipPlayable>(),
        new Dictionary<AnimationClip, AnimationClipPlayable>()
    };
    private readonly Dictionary<AnimationClip, AnimationClip> EventFreeClips = new Dictionary<AnimationClip, AnimationClip>(); // 이벤트를 뺀 클립 사본
    private readonly List<AnimatorClipInfo> ClipInfos = new List<AnimatorClipInfo>(); // 클립 조회 재사용 목록


    // Animator 계산 전 매 프레임 호출 — 재생 중인 상체 클립 · 기준 자세 · 비율 갱신
    public void UpdateMotion(Animator animator, float deltaTime)
    {
        if (IsBindFailed || !animator.isInitialized) return;
        if (!Graph.IsValid() && !Bind(animator)) return;

        int upper = (int)EAnimatorLayer.Upper;
        float step = deltaTime * animator.speed;
        bool inTransition = animator.IsInTransition(upper);
        float transition = inTransition ? animator.GetAnimatorTransitionInfo(upper).normalizedTime : 0f;

        animator.GetCurrentAnimatorClipInfo(upper, ClipInfos);
        float currentWeight = SetOverlay(0, animator.GetCurrentAnimatorStateInfo(upper), 1f - transition, step);

        float nextWeight = 0f;
        if (inTransition)
        {
            animator.GetNextAnimatorClipInfo(upper, ClipInfos);
            nextWeight = SetOverlay(1, animator.GetNextAnimatorStateInfo(upper), transition, step);
        }

        float overlayWeight = currentWeight + nextWeight;
        if (overlayWeight > 0f)
        {
            OverlayMixer.SetInputWeight(0, currentWeight / overlayWeight);
            OverlayMixer.SetInputWeight(1, nextWeight / overlayWeight);
        }
        UpdateReference(animator);

        float fullWeight = animator.GetLayerWeight((int)EAnimatorLayer.Full) * (1f - StateWeight(animator, EAnimatorLayer.Full, EmptyState));
        TorsoBlendJob job = Blend.GetJobData<TorsoBlendJob>();
        job.OverlayWeight = overlayWeight * animator.GetLayerWeight(upper) * (1f - fullWeight);
        job.WalkMotion    = WalkMotion;
        Blend.SetJobData(job);
    }

    // 그래프 · 네이티브 메모리 · 클립 사본 해제
    public void Dispose()
    {
        if (Graph.IsValid()) Graph.Destroy();
        if (TorsoBones.IsCreated) TorsoBones.Dispose();
        if (TorsoTargets.IsCreated) TorsoTargets.Dispose();

        foreach (AnimationClip copy in EventFreeClips.Values) Object.Destroy(copy);
        EventFreeClips.Clear();
        IsBindFailed = false;
        SlotPlayables[0].Clear();
        SlotPlayables[1].Clear();
        Array.Clear(OverlayClips, 0, OverlayClips.Length);
    }

    // 그래프 구성 — 상체 클립 · 기준 자세를 입력으로 받아 Animator 결과 위에서 계산
    private bool Bind(Animator animator)
    {
        AnimationClip idle       = FindClip(animator, IdleClipName);
        AnimationClip aim        = FindClip(animator, AimClipName);
        AnimationClip twoHandAim = FindClip(animator, TwoHandAimClipName);
        Transform     hips       = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
        if (idle == null || aim == null || twoHandAim == null || hips == null)
        {
            IsBindFailed = true;
            Debug.LogWarning("[PlayerUpperBodyBlend] 기준 자세 클립 또는 골반을 찾지 못해 상체 보정을 끕니다.");
            return false;
        }

        var torso = new List<Transform>();
        foreach (HumanBodyBones bone in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest })
        {
            Transform boneTransform = animator.GetBoneTransform(bone);
            if (boneTransform != null) torso.Add(boneTransform);
        }

        TorsoBones   = new NativeArray<TransformStreamHandle>(torso.Count, Allocator.Persistent);
        TorsoTargets = new NativeArray<Quaternion>(torso.Count, Allocator.Persistent);
        for (int i = 0; i < torso.Count; i++) TorsoBones[i] = animator.BindStreamTransform(torso[i]);

        Graph = PlayableGraph.Create("Player Upper Body Blend");
        Graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

        OverlayMixer = AnimationMixerPlayable.Create(Graph, 2);
        MoveMixer    = CreateReferenceMixer(idle, aim, twoHandAim);
        StandMixer   = CreateReferenceMixer(idle, aim, twoHandAim);

        Blend = AnimationScriptPlayable.Create(Graph, new TorsoBlendJob
        {
            Hips    = animator.BindStreamTransform(hips),
            Bones   = TorsoBones,
            Targets = TorsoTargets
        });
        Blend.SetProcessInputs(false);
        Blend.AddInput(OverlayMixer, 0, 1f);
        Blend.AddInput(MoveMixer, 0, 1f);
        Blend.AddInput(StandMixer, 0, 1f);

        var output = AnimationPlayableOutput.Create(Graph, "Upper Body Blend", animator);
        output.SetAnimationStreamSource(AnimationStreamSource.PreviousInputs);
        output.SetSortingOrder(500); // 애니메이터(0) 다음
        output.SetSourcePlayable(Blend);
        Graph.Play();
        return true;
    }

    // 믹서 칸에 클립 연결 · 시간 맞춤 — 클립이 없으면 비율 0
    private float SetOverlay(int slot, AnimatorStateInfo state, float weight, float step)
    {
        if (ClipInfos.Count == 0) return 0f;

        AnimationClip clip = ClipInfos[0].clip;
        if (OverlayClips[slot] != clip)
        {
            if (!SlotPlayables[slot].TryGetValue(clip, out AnimationClipPlayable playable))
                SlotPlayables[slot][clip] = playable = CreateClipPlayable(clip);

            if (OverlayClips[slot] != null) Graph.Disconnect(OverlayMixer, slot);
            Graph.Connect(playable, 0, OverlayMixer, slot);
            OverlayClips[slot]     = clip;
            OverlayPlayables[slot] = playable;
        }

        OverlayPlayables[slot].SetTime(GetClipTime(state, clip, step));
        return weight;
    }

    // Animator가 이번 프레임에 계산할 클립 시간 — 역재생은 끝에서 앞으로
    private static double GetClipTime(AnimatorStateInfo state, AnimationClip clip, float step)
    {
        float normalized = state.normalizedTime + (state.length > 0f ? step / state.length : 0f);
        normalized = state.loop ? Mathf.Repeat(normalized, 1f) : Mathf.Clamp01(normalized);
        return (state.speed < 0f ? 1f - normalized : normalized) * clip.length;
    }

    // 기준 자세 비율 — 일반 이동 · 달리기는 Idle, 조준 걷기는 나이프 준비 자세, 서 있을 때는 그 무기의 조준 자세
    private void UpdateReference(Animator animator)
    {
        float aim     = StateWeight(animator, EAnimatorLayer.Base, AimMoveState);
        float speed   = Mathf.Clamp(animator.GetFloat(SpeedType), 0f, 2f);
        float stand   = 1f - Mathf.Min(speed, 1f);
        float run     = Mathf.Max(speed - 1f, 0f);
        float walk    = 1f - stand - run;
        float twoHand = Mathf.RoundToInt(animator.GetFloat(WeaponMeleeType)) == (int)EWeaponMeleeType.TwoHand_Blunt ? 1f : 0f;

        MoveMixer.SetInputWeight(0, 1f - aim + aim * run);
        MoveMixer.SetInputWeight(1, aim * (walk + stand * (1f - twoHand)));
        MoveMixer.SetInputWeight(2, aim * stand * twoHand);

        StandMixer.SetInputWeight(0, 1f - aim);
        StandMixer.SetInputWeight(1, aim * (1f - twoHand));
        StandMixer.SetInputWeight(2, aim * twoHand);
    }

    // 기준 자세 3개를 담은 믹서 생성
    private AnimationMixerPlayable CreateReferenceMixer(params AnimationClip[] clips)
    {
        AnimationMixerPlayable mixer = AnimationMixerPlayable.Create(Graph, clips.Length);
        for (int i = 0; i < clips.Length; i++) Graph.Connect(CreateClipPlayable(clips[i]), 0, mixer, i);
        return mixer;
    }

    // 멈춘 상태의 재생 노드 생성 — 이벤트가 두 번 불리지 않도록 사본 사용
    private AnimationClipPlayable CreateClipPlayable(AnimationClip clip)
    {
        AnimationClipPlayable playable = AnimationClipPlayable.Create(Graph, GetEventFreeClip(clip));
        playable.SetApplyFootIK(false);
        playable.SetApplyPlayableIK(false);
        playable.Pause();
        return playable;
    }

    // 애니메이션 이벤트를 뺀 클립
    private AnimationClip GetEventFreeClip(AnimationClip clip)
    {
        if (clip.events.Length == 0) return clip;
        if (EventFreeClips.TryGetValue(clip, out AnimationClip copy)) return copy;

        copy = Object.Instantiate(clip);
        copy.events = Array.Empty<AnimationEvent>();
        EventFreeClips[clip] = copy;
        return copy;
    }

    // 컨트롤러에서 이름으로 클립 찾기
    private static AnimationClip FindClip(Animator animator, string clipName)
    {
        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
            if (clip.name == clipName) return clip;
        return null;
    }

    // 레이어에서 그 상태가 차지하는 비율
    private static float StateWeight(Animator animator, EAnimatorLayer layer, int state)
    {
        int index = (int)layer;
        float current = animator.GetCurrentAnimatorStateInfo(index).shortNameHash == state ? 1f : 0f;
        if (!animator.IsInTransition(index)) return current;

        float next = animator.GetNextAnimatorStateInfo(index).shortNameHash == state ? 1f : 0f;
        return Mathf.Lerp(current, next, animator.GetAnimatorTransitionInfo(index).normalizedTime);
    }

    // 허리 · 가슴 회전 계산 — 입력 0 상체 자세, 1 이동 기준 자세, 2 서 있는 기준 자세
    private struct TorsoBlendJob : IAnimationJob
    {
        public TransformStreamHandle Hips;                  // 상체 자세를 서 있는 골반으로 옮길 때 사용
        public NativeArray<TransformStreamHandle> Bones;    // 척추 → 가슴 순서
        public NativeArray<Quaternion>            Targets;  // 부모를 돌리기 전에 계산한 목표 회전
        public float OverlayWeight;                         // 상체 자세 적용 비율
        public float WalkMotion;                            // 걷기 움직임을 더하는 비율

        public void ProcessRootMotion(AnimationStream stream) { }

        public void ProcessAnimation(AnimationStream stream)
        {
            if (OverlayWeight <= 0f) return;

            AnimationStream overlay = stream.GetInputStream(0);
            AnimationStream move    = stream.GetInputStream(1);
            AnimationStream stand   = stream.GetInputStream(2);
            if (!overlay.isValid || !move.isValid || !stand.isValid) return;

            Quaternion toStandHips = Hips.GetRotation(stand) * Quaternion.Inverse(Hips.GetRotation(overlay));
            for (int i = 0; i < Bones.Length; i++)
            {
                TransformStreamHandle bone = Bones[i];
                Quaternion walking  = bone.GetRotation(stream);
                Quaternion additive = walking * Quaternion.Inverse(bone.GetRotation(move));
                Quaternion pose     = toStandHips * bone.GetRotation(overlay);
                Quaternion target   = Quaternion.Slerp(Quaternion.identity, additive, WalkMotion) * pose;
                Targets[i] = Quaternion.Slerp(walking, target, OverlayWeight);
            }

            for (int i = 0; i < Bones.Length; i++) Bones[i].SetRotation(stream, Targets[i]);
        }
    }
}
