using UnityEngine;

[DisallowMultipleComponent]
public class AnimationPreview : MonoBehaviour
{
    [Tooltip("씬에서 프레임별로 확인할 애니메이션 클립")]
    public AnimationClip Clip;
}
