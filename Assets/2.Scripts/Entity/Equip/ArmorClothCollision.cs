using System.Collections.Generic;
using UnityEngine;

// 애니메이션으로 이동한 옷과 몸 사이의 마찰 없는 단방향 접촉 제약
[ExecuteAlways, DefaultExecutionOrder(10000)]
[DisallowMultipleComponent]
public sealed class ArmorClothCollision : MonoBehaviour
{
    private static readonly Dictionary<(SkinnedMeshRenderer, Mesh), ArmorClothBody> Bodies = new();
    private static readonly List<ArmorClothCollision> Active = new(); // 접촉 계산을 하는 옷 — 한 프레임의 계산을 함께 예약해 워커에서 동시에 돌린다
    private static int BatchFrame = -1; // 함께 예약을 마친 프레임
    private SkinnedMeshRenderer Garment;
    private ArmorClothBody Body;
    private ArmorClothSolver Solver; // 그룹 · 접촉 샘플 · 이웃과 프레임 계산 (Burst 잡)
    private Mesh Source, Working;
    private Transform[] Bones;
    private Matrix4x4[] BindPoses, BoneMatrices;
    private int LastRevision = -1;
    private int LastQuality;
    private bool WasDeformed; // 직전 프레임에 정점이 밀렸는지 (안 밀린 프레임은 메쉬 재업로드 생략)
    private bool Pending;     // 예약한 계산을 아직 메쉬에 올리지 않음

#if UNITY_EDITOR
    static ArmorClothCollision()
    {
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += ReleaseAll;
    }

    // 스크립트를 다시 불러오기 전에 네이티브 메모리 해제
    private static void ReleaseAll()
    {
        for (int i = Active.Count - 1; i >= 0; i--)
            if (Active[i] != null) Active[i].Clear();
        Active.Clear();
        foreach (ArmorClothBody body in Bodies.Values) body.Dispose();
        Bodies.Clear();
    }
#endif

    public void Initialize(SkinnedMeshRenderer garment, SkinnedMeshRenderer body, Mesh originalBody)
    {
        Clear();
        Garment = garment;
        if (garment == null || body == null || originalBody == null || !originalBody.isReadable) return;
        var key = (body, originalBody);
        if (!Bodies.TryGetValue(key, out Body))
        {
            Body = new ArmorClothBody(body, originalBody);
            Bodies.Add(key, Body);
        }
        Body.Users++;
        Active.Add(this);
        SetSourceMesh(garment.sharedMesh);
    }

    public void SetSourceMesh(Mesh mesh)
    {
        if (Garment == null) return;
        if (Source == mesh && Working != null) return;
        ReleaseSolver();
        Garment.sharedMesh = mesh;
        ReleaseMesh(Working);
        Working = null;
        Source = mesh;
        LastRevision = -1;
        WasDeformed = false;
        if (mesh == null || !mesh.isReadable || Body == null) return;
        Bones = Garment.bones;
        BindPoses = mesh.bindposes;
        if (Bones.Length == 0 || BindPoses.Length != Bones.Length) return;
        Solver = ArmorClothSolver.Create(mesh, Bones.Length, Body); // 그룹 · 접촉 샘플 · 이웃 목록
        if (Solver == null) return;
        BoneMatrices = new Matrix4x4[Bones.Length];
        Working = Instantiate(mesh);
        Working.name = mesh.name + "_Contact";
        Working.hideFlags = HideFlags.HideAndDontSave;
        Working.MarkDynamic();
        Garment.sharedMesh = Working;
    }

    private void LateUpdate()
    {
        if (!Application.IsPlaying(gameObject)) return;
        if (BatchFrame != Time.frameCount)
        {
            // 이번 프레임에 계산할 옷을 모두 먼저 예약 — 옷마다 따로 기다리지 않게
            BatchFrame = Time.frameCount;
            for (int i = 0; i < Active.Count; i++)
            {
                ArmorClothCollision other = Active[i];
                if (other != null && other.isActiveAndEnabled && Application.IsPlaying(other.gameObject)) other.ScheduleSolve();
            }
        }
        SolveContacts();
    }
    private void OnDestroy() => Clear();

    public void SolveContacts()
    {
        ScheduleSolve();
        CompleteSolve();
    }

    // 이번 자세의 접촉 계산 예약 — 자세가 그대로면 하지 않는다
    private void ScheduleSolve()
    {
        if (Pending || Working == null || Solver == null || Body == null || !Body.Prepare()) return;
        int quality = ArmorClothBody.InfluenceCount(Garment);
        if (LastRevision == Body.Revision && LastQuality == quality) return;
        LastRevision = Body.Revision;
        LastQuality = quality;
        for (int i = 0; i < Bones.Length; i++)
            BoneMatrices[i] = Body.WorldToCollision * (Bones[i] != null ? Bones[i].localToWorldMatrix * BindPoses[i] : Garment.localToWorldMatrix);
        Body.AddReader(Solver.Schedule(BoneMatrices, quality, WasDeformed, Body.Capsules));
        Pending = true;
    }

    // 예약한 계산을 기다려 메쉬에 올림
    private void CompleteSolve()
    {
        if (!Pending) return;
        Pending = false;
        if (!Solver.Complete(out bool deformed)) return; // 충돌 없음 + 이전 프레임도 변형 없음 — 메쉬 재업로드 생략
        WasDeformed = deformed;
        Solver.Upload(Working);
    }

    private void ReleaseSolver()
    {
        Pending = false;
        if (Solver == null) return;
        Solver.Dispose(); // 예약한 계산이 있으면 끝난 뒤 해제
        Solver = null;
    }

    private void Clear()
    {
        ReleaseSolver();
        if (Garment != null && Working != null && Garment.sharedMesh == Working) Garment.sharedMesh = Source;
        ReleaseMesh(Working);
        Working = null;
        Source = null;
        Garment = null;
        Active.Remove(this);
        if (Body != null && --Body.Users == 0)
        {
            Bodies.Remove((Body.Skin, Body.Original));
            Body.Dispose();
        }
        Body = null;
    }

    private static void ReleaseMesh(Mesh mesh)
    {
        if (mesh == null) return;
        if (Application.isPlaying) Destroy(mesh);
        else DestroyImmediate(mesh);
    }
}
