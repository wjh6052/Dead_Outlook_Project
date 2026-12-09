using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

// 소리 종류 — 종류별 클립 · 값은 Mgr_Sound의 개별 변수에서 (ThrowSound 등)
public enum ESoundType
{
    Throw,      // 던지기
    GlassBreak, // 유리 깨짐
    PlayerHurt, // 플레이어 피격 신음
    KnifeStab,  // 나이프 암살 — 찌름
    KnifePull,  // 나이프 암살 — 뽑음
    Push,       // 밀치기
    BodyFall,   // 좀비 쓰러짐 · 플레이어
    Struggle,   // 잡혔을 때 몸싸움
    CorpseSearch, // 시체 뒤지기
    HideoutDoorOpen,  // 출격 — 은신처 철문 열림 (2D)
    HideoutDoorClose, // 탈출 — 은신처 철문 닫힘 (2D)
    FoodWrapper,    // 먹기 시작 — 음식 포장 뜯기
    Eat,            // 먹기 — 베어 물고 씹기
    Drink,          // 마시기
    Bandage,        // 붕대 감기
    Pill,           // 알약 먹기
    LieBed,         // 침대에 눕기
    LieSleepingBag, // 침낭에 눕기
    FurnitureInstall,    // 은신처 가구 설치 · 이동
    FurnitureDemolish,   // 은신처 가구 해체
    SleepingBagInstall,  // 침낭 설치 · 이동 — 펼치기
    SleepingBagDemolish, // 침낭 해체 — 말기
    DoorBang,        // 좀비가 철문 두드림
    DoorBreak,       // 철문 부서짐
    GlassDoorBang,   // 좀비가 유리문 두드림
    GlassDoorBreak,  // 유리문 깨짐
}

// 무기 소리 종류 — 무기 종류(EWeaponMeleeType)별 클립은 Mgr_Sound의 WeaponSounds에서
public enum EWeaponSoundType
{
    Swing,       // 휘두르기
    // 지금 안 씀 — 무기 소리 넣을 때 되살림
    // Hit,         // 살 타격
    // Assassinate, // 암살
}

// 음량 종류 — 믹서 노출 변수 이름 = {종류}Volume (예: SFXVolume)
public enum EVolumeType
{
    Master, // 전체
    SFX,    // 효과음
    BGM,    // 배경음
    UI,     // UI
}

// 소리 종류별 값
[System.Serializable]
public struct FSoundSetting
{
    // 지금 안 씀 — 개별 변수라 종류 칸 필요 없음
    // [Tooltip("소리 종류")]
    // public ESoundType  Type;        // 종류
    [Tooltip("재생할 클립 — 여러 개면 무작위로 하나")]
    public AudioClip[] Clips;       // 클립
    [Tooltip("음량 (0~1)")]
    [Range(0f, 1f)]
    public float       Volume;      // 음량
    [Tooltip("들리는 최대 거리 (m) — 이 거리에서 0")]
    public float       MaxDistance; // 최대 거리
}

// 발소리 종류 — 소음(ENoiseType)과 별개, 플레이어가 듣는 소리
public enum EFootstepType
{
    Walk,       // 걷기
    Run,        // 뛰기
    CrouchWalk, // 웅크려 걷기
    CrouchRun,  // 웅크려 뛰기
}

// 발 종류별 발소리 클립
[System.Serializable]
public struct FFootstepSound
{
    [Tooltip("발 종류")]
    public EFootwearType Footwear; // 발 종류
    [Tooltip("걷기 클립 — 여러 개면 무작위로 하나")]
    public AudioClip[]  Walk;      // 걷기
    [Tooltip("이 발 종류의 걷기 음량 — 위의 걷기 크기에 곱함")]
    [Range(0f, 1f)]
    public float        WalkVolume;      // 걷기 음량
    [Tooltip("뛰기 클립")]
    public AudioClip[]  Run;       // 뛰기
    [Tooltip("이 발 종류의 뛰기 음량 — 위의 뛰기 크기에 곱함")]
    [Range(0f, 1f)]
    public float        RunVolume;       // 뛰기 음량
    [Tooltip("웅크려 걷기 클립")]
    public AudioClip[]  CrouchWalk; // 웅크려 걷기
    [Tooltip("이 발 종류의 웅크려 걷기 음량 — 위의 앉아서 걷기 크기에 곱함")]
    [Range(0f, 1f)]
    public float        CrouchWalkVolume; // 웅크려 걷기 음량
    [Tooltip("웅크려 뛰기 클립")]
    public AudioClip[]  CrouchRun; // 웅크려 뛰기
    [Tooltip("이 발 종류의 웅크려 뛰기 음량 — 위의 앉아서 뛰기 크기에 곱함")]
    [Range(0f, 1f)]
    public float        CrouchRunVolume; // 웅크려 뛰기 음량
}

// 좀비 목소리 종류 — 성별(EZombieGender)별 클립은 Mgr_Sound의 ZombieVoices에서 (지금은 모든 좀비 공통 — ZombieVoiceSounds)
public enum EZombieVoiceType
{
    Idle,  // 대기 신음
    Alert, // 경계
    Chase, // 추격 포효
    Grab,  // 잡기
    Bite,  // 물기
    Hit,   // 피격
    Death, // 사망
}

// 지금 안 씀 — 좀비 목소리 넣을 때 되살림
// // 좀비 성별별 목소리 클립
// [System.Serializable]
// public struct FZombieVoice
// {
    // [Tooltip("좀비 성별")]
    // public EZombieGender Gender; // 성별
    // [Tooltip("대기 신음 클립 — 여러 개면 무작위로 하나")]
    // public AudioClip[]   Idle;   // 대기
    // [Tooltip("경계 클립")]
    // public AudioClip[]   Alert;  // 경계
    // [Tooltip("추격 포효 클립")]
    // public AudioClip[]   Chase;  // 추격
    // [Tooltip("잡기 클립")]
    // public AudioClip[]   Grab;   // 잡기
    // [Tooltip("물기 클립")]
    // public AudioClip[]   Bite;   // 물기
    // [Tooltip("피격 클립")]
    // public AudioClip[]   Hit;    // 피격
    // [Tooltip("사망 클립")]
    // public AudioClip[]   Death;  // 사망
// }

// // 좀비 성별 · 나이대별 잡기 · 물기 클립
// [System.Serializable]
// public struct FZombieAgeVoice
// {
    // [Tooltip("좀비 성별")]
    // public EZombieGender Gender; // 성별
    // [Tooltip("좀비 나이대")]
    // public EZombieAge    Age;    // 나이대
    // [Tooltip("잡기 클립 — 여러 개면 무작위로 하나")]
    // public AudioClip[]   Grab;   // 잡기
    // [Tooltip("물기 클립")]
    // public AudioClip[]   Bite;   // 물기
// }

// 좀비 목소리 종류별 클립 — 모든 좀비 공통
[System.Serializable]
public struct FZombieVoiceSound
{
    [Tooltip("목소리 종류")]
    public EZombieVoiceType Type;  // 목소리 종류
    [Tooltip("클립 — 여러 개면 무작위로 하나")]
    public AudioClip[]      Clips; // 클립
}

// 근접 무기 종류별 소리 클립
[System.Serializable]
public struct FWeaponSound
{
    [Tooltip("근접 무기 종류")]
    public EWeaponMeleeType Weapon;      // 무기 종류
    [Tooltip("휘두르기 클립 — 여러 개면 무작위로 하나")]
    public AudioClip[]      Swing;       // 휘두르기
    // 지금 안 씀 — 무기 소리 넣을 때 되살림
    // [Tooltip("살 타격 클립")]
    // public AudioClip[]      Hit;         // 살 타격
    // [Tooltip("암살 클립")]
    // public AudioClip[]      Assassinate; // 암살
}

// 타격음 종류별 살 타격 클립
[System.Serializable]
public struct FWeaponHitSound
{
    [Tooltip("타격음 종류")]
    public EWeaponHitSoundType Type;  // 타격음 종류
    [Tooltip("살 타격 클립 — 여러 개면 무작위로 하나")]
    public AudioClip[]         Clips; // 클립
}

// 바닥 재질별 머티리얼 — 이 머티리얼을 밟으면 그 재질 발소리
[System.Serializable]
public struct FSurfaceMaterials
{
    [Tooltip("바닥 재질")]
    public ESurfaceType Surface;   // 재질
    [Tooltip("이 재질로 칠 바닥 머티리얼들")]
    public Material[]   Materials; // 머티리얼
}

// 소리 크기 · 거리
[System.Serializable]
public struct FSoundLevel
{
    [Tooltip("음량 (0~1)")]
    [Range(0f, 1f)]
    public float Volume;      // 음량
    [Tooltip("들리는 최대 거리 (m) — 이 거리에서 0")]
    public float MaxDistance; // 최대 거리
}

// 캐릭터별 목소리 클립
[System.Serializable]
public struct FCharacterVoice
{
    [Tooltip("캐릭터 종류")]
    public ECharacterType Character; // 캐릭터
    [Tooltip("재생할 클립 — 여러 개면 무작위로 하나")]
    public AudioClip[]    Clips;     // 클립
}

// 파밍 소리 종류 — 상자 종류(ELootContainer)를 여닫는 방식으로 묶음
public enum ELootSoundType
{
    Drawer,    // 철제 서랍 (책상 · 계산대 · 문서함)
    MetalDoor, // 철제 문 (사물함 · 코인락커 · 주방 · 약장)
    Fridge,    // 냉장고
    Cardboard, // 종이 박스
    Bag,       // 가방 지퍼
    Shelf,     // 매대 · 선반 뒤적이기
}

// 파밍 소리 종류별 여닫기 클립
[System.Serializable]
public struct FLootSound
{
    [Tooltip("파밍 소리 종류")]
    public ELootSoundType Type;  // 종류
    [Tooltip("열기 클립 — 여러 개면 무작위로 하나")]
    public AudioClip[]    Open;  // 열기
    [Tooltip("닫기 클립 — 비면 닫는 소리 없음")]
    public AudioClip[]    Close; // 닫기
}

public class Mgr_Sound : MonoBehaviour
{
    private const int    PoolSize     = 16;        // 처음 만들어 둘 AudioSource 수 (모자라면 더 만듦)
    private const string VolumePrefix = "Volume_"; // PlayerPrefs 키 앞부분 (예: Volume_SFX)

    [Header("믹서")]
    [Tooltip("음량을 조절할 믹서 (AudioMixer_Main)")]
    [SerializeField] private AudioMixer      Mixer;
    [Tooltip("효과음 출력 그룹 (SFX)")]
    [SerializeField] private AudioMixerGroup SFXGroup;

    // 개별 변수로 바뀜 (ThrowSound · GlassBreakSound · PlayerHurtSound)
    // [Header("소리 종류별 값")]
    // [Tooltip("종류마다 한 줄 — 같은 종류가 여러 줄이면 첫 줄만 씀")]
    // [SerializeField] private FSoundSetting[] Sounds;

    [Header("소리")]
    [Tooltip("던지기 — 클립 · 크기 · 거리")]
    [SerializeField] private FSoundSetting ThrowSound      = new FSoundSetting { Volume = 0.6f, MaxDistance = 10f };
    [Tooltip("유리 깨짐 — 클립 · 크기 · 거리")]
    [SerializeField] private FSoundSetting GlassBreakSound = new FSoundSetting { Volume = 1f,   MaxDistance = 30f };
    [Tooltip("플레이어 피격 신음 — 클립 · 크기 · 거리")]
    [SerializeField] private FSoundSetting PlayerHurtSound = new FSoundSetting { Volume = 0.8f, MaxDistance = 15f };
    [Tooltip("캐릭터별 피격 신음 클립 — 캐릭터마다 한 줄, 없으면 PlayerHurtSound 클립 (크기 · 거리는 PlayerHurtSound)")]
    [SerializeField] private FCharacterVoice[] PlayerHurtVoices;
    [Tooltip("캐릭터별 사망 비명 클립 — 캐릭터마다 한 줄, 없으면 피격 신음 (크기 · 거리는 PlayerHurtSound)")]
    [SerializeField] private FCharacterVoice[] PlayerDeathVoices;
    [Tooltip("밀치기 — 클립 · 크기 · 거리 (기합도 이 크기 · 거리)")]
    [SerializeField] private FSoundSetting PushSound       = new FSoundSetting { Volume = 0.8f, MaxDistance = 15f };
    [Tooltip("캐릭터별 밀치기 기합 클립 — 캐릭터마다 한 줄, 없으면 기합 없음")]
    [SerializeField] private FCharacterVoice[] PlayerEffortVoices;
    [Tooltip("잡혔을 때 몸싸움 — 클립 · 크기 · 거리 (버둥 기합도 이 크기 · 거리)")]
    [SerializeField] private FSoundSetting StruggleSound   = new FSoundSetting { Volume = 0.8f, MaxDistance = 15f };
    [Tooltip("캐릭터별 버둥 기합 클립 — 캐릭터마다 한 줄, 없으면 기합 없음")]
    [SerializeField] private FCharacterVoice[] PlayerStruggleVoices;
    [Tooltip("나이프 암살 찌름 — 클립 · 크기 · 거리")]
    [SerializeField] private FSoundSetting KnifeStabSound  = new FSoundSetting { Volume = 0.8f, MaxDistance = 10f };
    [Tooltip("나이프 암살 뽑음 — 클립 · 크기 · 거리")]
    [SerializeField] private FSoundSetting KnifePullSound  = new FSoundSetting { Volume = 0.8f, MaxDistance = 10f };
    [Tooltip("좀비 쓰러짐 — 클립 · 크기 · 거리")]
    [SerializeField] private FSoundSetting BodyFallSound   = new FSoundSetting { Volume = 0.8f, MaxDistance = 15f };
    [Tooltip("시체 뒤지기 — 클립 · 크기 · 거리")]
    [SerializeField] private FSoundSetting CorpseSearchSound = new FSoundSetting { Volume = 0.8f, MaxDistance = 10f };
    [Tooltip("출격 — 은신처 철문 열림 클립 · 크기 (2D, 거리 안 씀)")]
    [SerializeField] private FSoundSetting HideoutDoorOpenSound  = new FSoundSetting { Volume = 0.8f };
    [Tooltip("탈출 — 은신처 철문 닫힘 클립 · 크기 (2D, 거리 안 씀)")]
    [SerializeField] private FSoundSetting HideoutDoorCloseSound = new FSoundSetting { Volume = 0.8f };
    [Tooltip("먹기 시작 — 음식 포장 뜯기 클립 · 크기 · 거리")]
    [SerializeField] private FSoundSetting FoodWrapperSound    = new FSoundSetting { Volume = 0.8f, MaxDistance = 10f };
    [Tooltip("먹기 — 베어 물고 씹기 클립 · 크기 · 거리")]
    [SerializeField] private FSoundSetting EatSound            = new FSoundSetting { Volume = 0.8f, MaxDistance = 10f };
    [Tooltip("마시기 — 클립 · 크기 · 거리")]
    [SerializeField] private FSoundSetting DrinkSound          = new FSoundSetting { Volume = 0.8f, MaxDistance = 10f };
    [Tooltip("붕대 감기 — 클립 · 크기 · 거리")]
    [SerializeField] private FSoundSetting BandageSound        = new FSoundSetting { Volume = 0.8f, MaxDistance = 10f };
    [Tooltip("알약 먹기 — 클립 · 크기 · 거리")]
    [SerializeField] private FSoundSetting PillSound           = new FSoundSetting { Volume = 0.8f, MaxDistance = 10f };
    [Tooltip("침대에 눕기 — 클립 · 크기 · 거리")]
    [SerializeField] private FSoundSetting LieBedSound         = new FSoundSetting { Volume = 0.8f, MaxDistance = 10f };
    [Tooltip("침낭에 눕기 — 클립 · 크기 · 거리")]
    [SerializeField] private FSoundSetting LieSleepingBagSound = new FSoundSetting { Volume = 0.8f, MaxDistance = 10f };
    [Tooltip("은신처 가구 설치 · 이동 — 클립 · 크기 · 거리 (침낭 제외)")]
    [SerializeField] private FSoundSetting FurnitureInstallSound    = new FSoundSetting { Volume = 0.8f, MaxDistance = 15f };
    [Tooltip("은신처 가구 해체 — 클립 · 크기 · 거리 (침낭 제외)")]
    [SerializeField] private FSoundSetting FurnitureDemolishSound   = new FSoundSetting { Volume = 0.8f, MaxDistance = 15f };
    [Tooltip("침낭 설치 · 이동 (펼치기) — 클립 · 크기 · 거리")]
    [SerializeField] private FSoundSetting SleepingBagInstallSound  = new FSoundSetting { Volume = 0.8f, MaxDistance = 10f };
    [Tooltip("침낭 해체 (말기) — 클립 · 크기 · 거리")]
    [SerializeField] private FSoundSetting SleepingBagDemolishSound = new FSoundSetting { Volume = 0.8f, MaxDistance = 10f };
    [Tooltip("좀비가 철문 두드림 — 클립 · 크기 · 거리")]
    [SerializeField] private FSoundSetting DoorBangSound       = new FSoundSetting { Volume = 0.8f, MaxDistance = 20f };
    [Tooltip("철문 부서짐 — 클립 · 크기 · 거리")]
    [SerializeField] private FSoundSetting DoorBreakSound      = new FSoundSetting { Volume = 1f,   MaxDistance = 30f };
    [Tooltip("좀비가 유리문 두드림 — 클립 · 크기 · 거리")]
    [SerializeField] private FSoundSetting GlassDoorBangSound  = new FSoundSetting { Volume = 0.8f, MaxDistance = 20f };
    [Tooltip("유리문 깨짐 — 클립 · 크기 · 거리")]
    [SerializeField] private FSoundSetting GlassDoorBreakSound = new FSoundSetting { Volume = 1f,   MaxDistance = 30f };

    [Header("파밍 소리")]
    [Tooltip("파밍 소리 종류마다 한 줄 — 같은 종류가 여러 줄이면 첫 줄만 씀")]
    [SerializeField] private FLootSound[] LootSounds;
    [Tooltip("상자 여닫기 크기 · 거리")]
    [SerializeField] private FSoundLevel  LootLevel = new FSoundLevel { Volume = 0.8f, MaxDistance = 10f };

    [Header("무기 소리")]
    [Tooltip("근접 무기 종류마다 한 줄 — 같은 종류가 여러 줄이면 첫 줄만 씀")]
    [SerializeField] private FWeaponSound[] WeaponSounds;
    [Tooltip("휘두르기 크기 · 거리")]
    [SerializeField] private FSoundLevel    SwingLevel       = new FSoundLevel { Volume = 0.7f, MaxDistance = 15f };
    [Tooltip("타격음 종류마다 한 줄 — 같은 종류가 여러 줄이면 첫 줄만 씀")]
    [SerializeField] private FWeaponHitSound[] WeaponHitSounds;
    [Tooltip("살 타격 크기 · 거리")]
    [SerializeField] private FSoundLevel    HitLevel         = new FSoundLevel { Volume = 0.8f, MaxDistance = 20f };
    // 지금 안 씀 — 무기 소리 넣을 때 되살림
    // [Tooltip("암살 크기 · 거리")]
    // [SerializeField] private FSoundLevel    AssassinateLevel = new FSoundLevel { Volume = 0.8f, MaxDistance = 10f };

    [Header("좀비 목소리")]
    [Tooltip("목소리 종류마다 한 줄 (모든 좀비 공통) — 같은 종류가 여러 줄이면 첫 줄만 씀")]
    [SerializeField] private FZombieVoiceSound[] ZombieVoiceSounds;
    [Tooltip("좀비 목소리 크기 · 거리")]
    [SerializeField] private FSoundLevel    ZombieVoiceLevel = new FSoundLevel { Volume = 0.8f, MaxDistance = 20f };
    // 지금 안 씀 — 좀비 목소리 넣을 때 되살림
    // [Tooltip("성별마다 한 줄 — 같은 성별이 여러 줄이면 첫 줄만 씀")]
    // [SerializeField] private FZombieVoice[] ZombieVoices;
    // [Tooltip("성별 · 나이대마다 한 줄 — 잡기 · 물기는 여기 먼저, 없으면 ZombieVoices의 성별 클립")]
    // [SerializeField] private FZombieAgeVoice[] ZombieAgeVoices;

    [Header("발소리")]
    [Tooltip("모든 발소리 전체 크기 — 동작별 · 발 종류별 크기에 곱함")]
    [Range(0f, 1f)]
    [SerializeField] private float FootstepVolume   = 1f;
    [Tooltip("걷기 크기")]
    [Range(0f, 1f)]
    [SerializeField] private float WalkVolume       = 0.6f;
    [Tooltip("뛰기 크기")]
    [Range(0f, 1f)]
    [SerializeField] private float RunVolume        = 0.8f;
    [Tooltip("앉아서 걷기 크기")]
    [Range(0f, 1f)]
    [SerializeField] private float CrouchWalkVolume = 0.25f;
    [Tooltip("앉아서 뛰기 크기")]
    [Range(0f, 1f)]
    [SerializeField] private float CrouchRunVolume  = 0.4f;
    [Tooltip("걷기가 들리는 최대 거리 (m)")]
    [SerializeField] private float WalkDistance       = 15f;
    [Tooltip("뛰기가 들리는 최대 거리 (m)")]
    [SerializeField] private float RunDistance        = 20f;
    [Tooltip("앉아서 걷기가 들리는 최대 거리 (m)")]
    [SerializeField] private float CrouchWalkDistance = 5f;
    [Tooltip("앉아서 뛰기가 들리는 최대 거리 (m)")]
    [SerializeField] private float CrouchRunDistance  = 8f;
    [Tooltip("발소리 음높이 흔들림 폭 (0.05 = ±5%)")]
    [Range(0f, 0.3f)]
    [SerializeField] private float            FootstepPitchRange = 0.05f;
    [Tooltip("발 종류마다 한 줄 (세부 크기) — 같은 발 종류가 여러 줄이면 첫 줄만 씀")]
    [SerializeField] private FFootstepSound[] Footsteps;
    [Tooltip("재질별 바닥 머티리얼 — 밟은 바닥의 머티리얼로 재질 판단 (FloorSurface가 있으면 그쪽 먼저)")]
    [HideInInspector] // 지금 바닥은 돌로 통일 — 저장된 연결만 유지
    [SerializeField] private FSurfaceMaterials[] SurfaceMaterials;
    // 지금 안 씀 — 바닥 재질 소리 쓸 때 되살림
    // [Tooltip("FloorSurface도 없고 목록에도 없는 바닥의 재질")]
    // [HideInInspector] // 지금 바닥은 돌로 통일 — 저장된 값만 유지
    // [SerializeField] private ESurfaceType     DefaultSurface = ESurfaceType.Tile;

    // 개별 변수로 바뀜 (ThrowSound · GlassBreakSound · PlayerHurtSound)
    // private Dictionary<ESoundType, FSoundSetting>    SoundTable    = new Dictionary<ESoundType, FSoundSetting>();    // 종류 → 값
    private Dictionary<EFootwearType, FFootstepSound> FootstepTable = new Dictionary<EFootwearType, FFootstepSound>(); // 발 종류 → 발소리
    // 지금 안 씀 — 바닥 재질 소리 쓸 때 되살림
    // private Dictionary<Material, ESurfaceType>       MaterialTable = new Dictionary<Material, ESurfaceType>();       // 바닥 머티리얼 → 재질
    private Dictionary<EWeaponMeleeType, FWeaponSound> WeaponTable = new Dictionary<EWeaponMeleeType, FWeaponSound>(); // 무기 종류 → 소리
    private Dictionary<EWeaponHitSoundType, AudioClip[]> WeaponHitTable = new Dictionary<EWeaponHitSoundType, AudioClip[]>(); // 타격음 종류 → 살 타격 클립
    private Dictionary<EZombieVoiceType, AudioClip[]> ZombieVoiceTable = new Dictionary<EZombieVoiceType, AudioClip[]>(); // 목소리 종류 → 좀비 공통 클립
    // 지금 안 씀 — 좀비 목소리 넣을 때 되살림
    // private Dictionary<EZombieGender, FZombieVoice>    ZombieTable = new Dictionary<EZombieGender, FZombieVoice>();    // 성별 → 좀비 목소리
    // private Dictionary<(EZombieGender, EZombieAge), FZombieAgeVoice> ZombieAgeTable = new Dictionary<(EZombieGender, EZombieAge), FZombieAgeVoice>(); // 성별 · 나이대 → 잡기 · 물기
    private List<AudioSource>                     Pool       = new List<AudioSource>();                     // 재사용할 3D 재생기
    private Dictionary<AudioClip[], AudioClip>    LastClips  = new Dictionary<AudioClip[], AudioClip>();    // 클립 묶음 → 직전에 재생한 클립
    private AudioSource                           Source2D;                                                 // 위치 없는 2D 재생기 (출격 · 탈출)

    public static Mgr_Sound Inst;

    // 싱글톤 등록 — 사운드 준비는 Mgr_Game이 C_SoundMgrSetUp으로 실행
    private void Awake()
    {
        Inst = this;
    }

    // 준비 — 종류별 표 · 재생기 풀 만들기, 저장된 음량 적용, 결과를 onComplete로 전달 (Mgr_Game이 실행 · 대기)
    public IEnumerator C_SoundMgrSetUp(System.Action<bool> onComplete)
    {
        // 믹서 확인 — 없으면 알림 후 키 입력 시 게임 종료
        if (Mixer == null || SFXGroup == null)
        {
            yield return Mgr_Game.Inst.C_WaitAnyButton("사운드 준비 실패 — Mgr_Sound에 믹서 · SFX 그룹 연결 없음 (아무 키나 눌러 종료)");
            Mgr_Game.Inst.QuitGame(); // 키 입력 후 게임 종료
            yield break;
        }

        // 개별 변수로 바뀜 (ThrowSound · GlassBreakSound · PlayerHurtSound)
        // // 종류별 표
        // SoundTable.Clear();
        // foreach (FSoundSetting setting in Sounds)
        // {
            // if (SoundTable.ContainsKey(setting.Type)) continue; // 같은 종류 두 번째 줄부터 무시
            // SoundTable.Add(setting.Type, setting);
        // }

        // 발 종류별 발소리 표
        FootstepTable.Clear();
        foreach (FFootstepSound footstep in Footsteps)
        {
            if (FootstepTable.ContainsKey(footstep.Footwear)) continue; // 같은 발 종류 두 번째 줄부터 무시
            FootstepTable.Add(footstep.Footwear, footstep);
        }

        // 무기 종류별 소리 표
        WeaponTable.Clear();
        foreach (FWeaponSound weapon in WeaponSounds)
        {
            if (WeaponTable.ContainsKey(weapon.Weapon)) continue; // 같은 무기 두 번째 줄부터 무시
            WeaponTable.Add(weapon.Weapon, weapon);
        }

        // 타격음 종류별 살 타격 표
        WeaponHitTable.Clear();
        foreach (FWeaponHitSound hit in WeaponHitSounds)
        {
            if (WeaponHitTable.ContainsKey(hit.Type)) continue; // 같은 종류 두 번째 줄부터 무시
            WeaponHitTable.Add(hit.Type, hit.Clips);
        }

        // 좀비 목소리 종류별 표 (모든 좀비 공통)
        ZombieVoiceTable.Clear();
        foreach (FZombieVoiceSound voice in ZombieVoiceSounds)
        {
            if (ZombieVoiceTable.ContainsKey(voice.Type)) continue; // 같은 종류 두 번째 줄부터 무시
            ZombieVoiceTable.Add(voice.Type, voice.Clips);
        }

        // 지금 안 씀 — 좀비 목소리 넣을 때 되살림
        // // 성별별 좀비 목소리 표
        // ZombieTable.Clear();
        // foreach (FZombieVoice voice in ZombieVoices)
        // {
            // if (ZombieTable.ContainsKey(voice.Gender)) continue; // 같은 성별 두 번째 줄부터 무시
            // ZombieTable.Add(voice.Gender, voice);
        // }

        // // 성별 · 나이대별 잡기 · 물기 표
        // ZombieAgeTable.Clear();
        // foreach (FZombieAgeVoice voice in ZombieAgeVoices)
        // {
            // if (ZombieAgeTable.ContainsKey((voice.Gender, voice.Age))) continue; // 같은 성별 · 나이대 두 번째 줄부터 무시
            // ZombieAgeTable.Add((voice.Gender, voice.Age), voice);
        // }

        // 지금 안 씀 — 바닥 재질 소리 쓸 때 되살림
        // // 바닥 머티리얼 표
        // MaterialTable.Clear();
        // foreach (FSurfaceMaterials entry in SurfaceMaterials)
        // {
            // if (entry.Materials == null) continue;
            // foreach (Material material in entry.Materials)
                // if (material != null && !MaterialTable.ContainsKey(material)) MaterialTable.Add(material, entry.Surface); // 같은 머티리얼은 첫 재질만
        // }

        // 재생기 풀
        for (int i = Pool.Count; i < PoolSize; i++) CreateSource();

        // 2D 재생기 — 위치 없는 소리 (맵이 바뀌어도 끊기지 않음)
        if (Source2D == null)
        {
            Source2D = new GameObject("SFX_Source_2D").AddComponent<AudioSource>();
            Source2D.transform.SetParent(transform);
            Source2D.outputAudioMixerGroup = SFXGroup;
            Source2D.playOnAwake           = false;
            Source2D.spatialBlend          = 0f; // 2D
        }

        // 저장된 음량 적용
        foreach (EVolumeType type in System.Enum.GetValues(typeof(EVolumeType)))
            ApplyVolume(type, GetVolume(type));

        onComplete?.Invoke(true);
    }

    // ============================
    // 재생
    // ============================

    // 위치에서 재생 — 그 종류의 클립 중 무작위 하나를 3D로
    public void PlayAt(ESoundType type, Vector3 position)
    {
        FSoundSetting setting = GetSetting(type);
        Play(setting.Clips, setting.Volume, setting.MaxDistance, position, type.ToString());
    }

    // 위치 없이 재생 — 그 종류의 클립 중 무작위 하나를 2D로 (맵이 바뀌어도 끊기지 않음)
    public void Play2D(ESoundType type)
    {
        FSoundSetting setting = GetSetting(type);
        if (setting.Clips == null || setting.Clips.Length == 0) { Debug.LogWarning($"[Mgr_Sound] {type} 클립 없음"); return; }

        Source2D.PlayOneShot(setting.Clips[Random.Range(0, setting.Clips.Length)], setting.Volume);
    }

    // 종류 → 소리 값
    private FSoundSetting GetSetting(ESoundType type) => type switch
    {
        ESoundType.Throw      => ThrowSound,
        ESoundType.GlassBreak => GlassBreakSound,
        ESoundType.KnifeStab  => KnifeStabSound,
        ESoundType.KnifePull  => KnifePullSound,
        ESoundType.Push       => PushSound,
        ESoundType.BodyFall   => BodyFallSound,
        ESoundType.Struggle   => StruggleSound,
        ESoundType.CorpseSearch => CorpseSearchSound,
        ESoundType.HideoutDoorOpen  => HideoutDoorOpenSound,
        ESoundType.HideoutDoorClose => HideoutDoorCloseSound,
        ESoundType.FoodWrapper      => FoodWrapperSound,
        ESoundType.Eat              => EatSound,
        ESoundType.Drink            => DrinkSound,
        ESoundType.Bandage          => BandageSound,
        ESoundType.Pill             => PillSound,
        ESoundType.LieBed           => LieBedSound,
        ESoundType.LieSleepingBag   => LieSleepingBagSound,
        ESoundType.FurnitureInstall    => FurnitureInstallSound,
        ESoundType.FurnitureDemolish   => FurnitureDemolishSound,
        ESoundType.SleepingBagInstall  => SleepingBagInstallSound,
        ESoundType.SleepingBagDemolish => SleepingBagDemolishSound,
        ESoundType.DoorBang       => DoorBangSound,
        ESoundType.DoorBreak      => DoorBreakSound,
        ESoundType.GlassDoorBang  => GlassDoorBangSound,
        ESoundType.GlassDoorBreak => GlassDoorBreakSound,
        _                    => PlayerHurtSound,
    };

    // 플레이어 피격 신음 — 캐릭터 줄이 있으면 그 클립, 없으면 PlayerHurtSound 클립
    public void PlayPlayerHurt(ECharacterType character, Vector3 position)
    {
        AudioClip[] clips = PlayerHurtSound.Clips;
        if (PlayerHurtVoices != null)
            foreach (FCharacterVoice voice in PlayerHurtVoices)
                if (voice.Character == character) { clips = voice.Clips; break; }
        Play(clips, PlayerHurtSound.Volume, PlayerHurtSound.MaxDistance, position, $"{character} 피격 신음");
    }

    // 플레이어 사망 비명 — 캐릭터 줄이 없으면 피격 신음
    public void PlayPlayerDeath(ECharacterType character, Vector3 position)
    {
        if (PlayerDeathVoices != null)
            foreach (FCharacterVoice voice in PlayerDeathVoices)
                if (voice.Character == character) { Play(voice.Clips, PlayerHurtSound.Volume, PlayerHurtSound.MaxDistance, position, $"{character} 사망 비명"); return; }
        PlayPlayerHurt(character, position);
    }

    // 플레이어 밀치기 기합 — 캐릭터 줄이 없으면 재생 안 함
    public void PlayPlayerEffort(ECharacterType character, Vector3 position)
    {
        if (PlayerEffortVoices == null) return;
        foreach (FCharacterVoice voice in PlayerEffortVoices)
            if (voice.Character == character) { Play(voice.Clips, PushSound.Volume, PushSound.MaxDistance, position, $"{character} 기합"); return; }
    }

    // 플레이어 버둥 기합 — 캐릭터 줄이 없으면 재생 안 함
    public void PlayPlayerStruggle(ECharacterType character, Vector3 position)
    {
        if (PlayerStruggleVoices == null) return;
        foreach (FCharacterVoice voice in PlayerStruggleVoices)
            if (voice.Character == character) { Play(voice.Clips, StruggleSound.Volume, StruggleSound.MaxDistance, position, $"{character} 버둥 기합"); return; }
    }

    // 근접 무기 소리 — 무기 종류의 휘두르기 · 살 타격 · 암살 중 하나
    public void PlayWeapon(EWeaponSoundType type, EWeaponMeleeType weapon, Vector3 position)
    {
        if (!WeaponTable.TryGetValue(weapon, out FWeaponSound sound)) { Debug.LogWarning($"[Mgr_Sound] {weapon} 무기 소리 없음"); return; }

        switch (type)
        {
            case EWeaponSoundType.Swing:       Play(sound.Swing,       SwingLevel.Volume,       SwingLevel.MaxDistance,       position, $"{weapon} 휘두르기"); break;
            // 지금 안 씀 — 무기 소리 넣을 때 되살림
            // case EWeaponSoundType.Hit:         Play(sound.Hit,         HitLevel.Volume,         HitLevel.MaxDistance,         position, $"{weapon} 살 타격"); break;
            // case EWeaponSoundType.Assassinate: Play(sound.Assassinate, AssassinateLevel.Volume, AssassinateLevel.MaxDistance, position, $"{weapon} 암살"); break;
        }
    }

    // 살 타격 소리 — 무기의 타격음 종류로 (무기 종류와 별개)
    public void PlayWeaponHit(EWeaponHitSoundType type, Vector3 position)
    {
        if (!WeaponHitTable.TryGetValue(type, out AudioClip[] clips)) { Debug.LogWarning($"[Mgr_Sound] {type} 살 타격 소리 없음"); return; }

        Play(clips, HitLevel.Volume, HitLevel.MaxDistance, position, $"{type} 살 타격");
    }

    // 상자 여닫기 소리 — 닫기 클립이 비어 있으면 재생 안 함 (선반)
    public void PlayLoot(ELootSoundType type, bool isOpen, Vector3 position)
    {
        if (LootSounds == null) return;
        foreach (FLootSound sound in LootSounds)
        {
            if (sound.Type != type) continue;

            AudioClip[] clips = isOpen ? sound.Open : sound.Close;
            if (clips != null && clips.Length > 0) Play(clips, LootLevel.Volume, LootLevel.MaxDistance, position, $"{type} {(isOpen ? "열기" : "닫기")}");
            return;
        }
        Debug.LogWarning($"[Mgr_Sound] {type} 파밍 소리 없음");
    }

    // 좀비 목소리 — 모든 좀비 공통 클립 (성별 · 나이대 구분 없음)
    public void PlayZombie(EZombieVoiceType type, Vector3 position)
    {
        if (!ZombieVoiceTable.TryGetValue(type, out AudioClip[] clips)) { Debug.LogWarning($"[Mgr_Sound] 좀비 {type} 소리 없음"); return; }

        Play(clips, ZombieVoiceLevel.Volume, ZombieVoiceLevel.MaxDistance, position, $"좀비 {type}");
    }

    // 지금 안 씀 — 좀비 목소리 넣을 때 되살림
    // // 좀비 목소리 — 잡기 · 물기는 성별 · 나이대 클립 먼저, 나머지는 성별 클립
    // public void PlayZombie(EZombieVoiceType type, EZombieGender gender, EZombieAge age, Vector3 position)
    // {
        // if ((type == EZombieVoiceType.Grab || type == EZombieVoiceType.Bite) && ZombieAgeTable.TryGetValue((gender, age), out FZombieAgeVoice ageVoice))
        // {
            // AudioClip[] ageClips = type == EZombieVoiceType.Grab ? ageVoice.Grab : ageVoice.Bite;
            // if (ageClips != null && ageClips.Length > 0)
            // {
                // Play(ageClips, ZombieVoiceLevel.Volume, ZombieVoiceLevel.MaxDistance, position, $"{gender} {age} 좀비 {type}");
                // return;
            // }
        // }

        // if (!ZombieTable.TryGetValue(gender, out FZombieVoice voice)) { Debug.LogWarning($"[Mgr_Sound] {gender} 좀비 목소리 없음"); return; }

        // AudioClip[] clips = type switch
        // {
            // EZombieVoiceType.Alert => voice.Alert,
            // EZombieVoiceType.Chase => voice.Chase,
            // EZombieVoiceType.Grab  => voice.Grab,
            // EZombieVoiceType.Bite  => voice.Bite,
            // EZombieVoiceType.Hit   => voice.Hit,
            // EZombieVoiceType.Death => voice.Death,
            // _                      => voice.Idle,
        // };
        // Play(clips, ZombieVoiceLevel.Volume, ZombieVoiceLevel.MaxDistance, position, $"{gender} 좀비 {type}");
    // }

    // 발소리 — 신은 신발의 발 종류로 (바닥 재질 GetSurface는 지금 안 씀)
    public void PlayFootstep(EFootstepType step, EFootwearType footwear, Vector3 position)
    {
        if (!FootstepTable.TryGetValue(footwear, out FFootstepSound footstep)) { Debug.LogWarning($"[Mgr_Sound] {footwear} 발소리 없음"); return; }

        switch (step)
        {
            case EFootstepType.Run:        Play(footstep.Run,        FootstepVolume * RunVolume        * footstep.RunVolume,        RunDistance,        position, $"{footwear} 뛰기", FootstepPitchRange); break;
            case EFootstepType.CrouchWalk: Play(footstep.CrouchWalk, FootstepVolume * CrouchWalkVolume * footstep.CrouchWalkVolume, CrouchWalkDistance, position, $"{footwear} 웅크려 걷기", FootstepPitchRange); break;
            case EFootstepType.CrouchRun:  Play(footstep.CrouchRun,  FootstepVolume * CrouchRunVolume  * footstep.CrouchRunVolume,  CrouchRunDistance,  position, $"{footwear} 웅크려 뛰기", FootstepPitchRange); break;
            default:                       Play(footstep.Walk,       FootstepVolume * WalkVolume       * footstep.WalkVolume,       WalkDistance,       position, $"{footwear} 걷기", FootstepPitchRange); break;
        }
    }

    // 지금 안 씀 — 바닥 재질 소리 쓸 때 되살림
    // // 바닥 재질 — FloorSurface → 머티리얼 목록 → DefaultSurface 순
    // private ESurfaceType GetSurface(Collider ground, Vector3 position)
    // {
        // if (ground == null) return DefaultSurface;

        // FloorSurface floor = ground.GetComponentInParent<FloorSurface>();
        // if (floor != null) return floor.Surface;

        // Material material = GetGroundMaterial(ground, position);
        // if (material != null && MaterialTable.TryGetValue(material, out ESurfaceType surface)) return surface;
        // return DefaultSurface;
    // }

    // // 밟은 바닥의 머티리얼 — 머티리얼이 여러 개면 발밑 삼각형이 속한 것 (없으면 null)
    // private Material GetGroundMaterial(Collider ground, Vector3 position)
    // {
        // Renderer renderer = ground.GetComponent<Renderer>();
        // if (renderer == null) return null; // 보이지 않는 충돌체

        // Material[] materials = renderer.sharedMaterials;
        // if (materials.Length <= 1 || !(ground is MeshCollider meshCollider) || meshCollider.sharedMesh == null)
            // return materials.Length > 0 ? materials[0] : null;

        // // 발밑으로 레이 — 맞은 삼각형이 들어 있는 서브메시의 머티리얼
        // if (!ground.Raycast(new Ray(position + Vector3.up * 0.5f, Vector3.down), out RaycastHit hit, 1.5f)) return materials[0];

        // Mesh mesh  = meshCollider.sharedMesh;
        // int  index = hit.triangleIndex * 3; // 삼각형의 첫 인덱스 위치
        // for (int i = 0; i < mesh.subMeshCount && i < materials.Length; i++)
        // {
            // UnityEngine.Rendering.SubMeshDescriptor subMesh = mesh.GetSubMesh(i);
            // if (index >= subMesh.indexStart && index < subMesh.indexStart + subMesh.indexCount) return materials[i];
        // }
        // return materials[0];
    // }

    // 클립 중 무작위 하나를 위치에서 3D 재생 — 클립 없으면 경고 (label은 경고에 표시할 이름)
    // pitchRange > 0이면 직전 클립 빼고 고르고 음높이를 1 ± pitchRange로 흔듦
    private void Play(AudioClip[] clips, float volume, float maxDistance, Vector3 position, string label, float pitchRange = 0f)
    {
        if (clips == null || clips.Length == 0) { Debug.LogWarning($"[Mgr_Sound] {label} 클립 없음"); return; }

        AudioClip clip = clips[Random.Range(0, clips.Length)];
        if (pitchRange > 0f && clips.Length > 1 && LastClips.TryGetValue(clips, out AudioClip last) && clip == last)
            clip = clips[(System.Array.IndexOf(clips, clip) + Random.Range(1, clips.Length)) % clips.Length]; // 직전 클립이면 다른 칸으로
        if (pitchRange > 0f) LastClips[clips] = clip;

        AudioSource source = GetFreeSource();
        source.transform.position = position;
        source.clip               = clip;
        source.pitch              = pitchRange > 0f ? 1f + Random.Range(-pitchRange, pitchRange) : 1f; // 재생기 돌려 쓰므로 매번 넣음
        source.volume             = volume;
        source.maxDistance        = maxDistance;
        source.Play();
    }

    // 쉬는 재생기 — 다 쓰는 중이면 하나 더 만듦
    private AudioSource GetFreeSource()
    {
        foreach (AudioSource source in Pool)
            if (!source.isPlaying) return source;
        return CreateSource();
    }

    // 3D 재생기 하나 만들기 — Mgr_Sound 자식, SFX 그룹 출력
    private AudioSource CreateSource()
    {
        GameObject obj = new GameObject($"SFX_Source_{Pool.Count}");
        obj.transform.SetParent(transform);

        AudioSource source = obj.AddComponent<AudioSource>();
        source.outputAudioMixerGroup = SFXGroup;
        source.playOnAwake           = false;
        source.spatialBlend          = 1f;                       // 3D
        source.rolloffMode           = AudioRolloffMode.Linear;  // 최대 거리에서 0
        source.minDistance           = 1f;

        Pool.Add(source);
        return source;
    }

    // ============================
    // 음량
    // ============================

    // 저장된 음량 (0~1, 없으면 1)
    public float GetVolume(EVolumeType type)
    {
        return PlayerPrefs.GetFloat(VolumePrefix + type, 1f);
    }

    // 음량 바꾸기 — 저장 후 믹서에 적용
    public void SetVolume(EVolumeType type, float volume)
    {
        volume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(VolumePrefix + type, volume);
        ApplyVolume(type, volume);
    }

    // 믹서에 적용 — 0~1을 데시벨로 (0이면 -80dB 무음)
    private void ApplyVolume(EVolumeType type, float volume)
    {
        float db = volume <= 0.0001f ? -80f : Mathf.Log10(volume) * 20f;
        Mixer.SetFloat(type + "Volume", db);
    }
}
