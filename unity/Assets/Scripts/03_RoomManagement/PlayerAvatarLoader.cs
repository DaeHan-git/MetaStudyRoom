
using UnityEngine;

public class PlayerAvatarLoader : MonoBehaviour
{
    [Header("기존 고양이 Renderer")]
    [SerializeField]
    private SkinnedMeshRenderer catRenderer;

    [Header("아바타별 Material (UI 선택 순서)")]
    [SerializeField]
    private Material[] avatarMaterials = new Material[4];

    private const string AVATAR_KEY = "SelectedAvatarIndex";

    // 기존 코드와 호환하기 위한 함수
    public void ApplySelectedAvatar()
    {
        int selectedIndex =
            PlayerPrefs.GetInt(AVATAR_KEY, 0);

        TryApplySelectedAvatar(selectedIndex);
    }

    // 선택한 번호에 맞는 Material 적용
    public bool TryApplySelectedAvatar(int selectedIndex)
    {
        // Renderer 연결 확인
        if (catRenderer == null)
        {
            Debug.LogError(
                "[Avatar] Cat Renderer 연결 누락",
                this);

            return false;
        }

        // Material 배열 확인
        if (avatarMaterials == null ||
            avatarMaterials.Length != 4)
        {
            Debug.LogError(
                "[Avatar] Material 4개를 연결해 주세요.",
                this);

            return false;
        }

        // 아바타 번호 확인
        if (selectedIndex < 0 ||
            selectedIndex >= avatarMaterials.Length)
        {
            Debug.LogError(
                "[Avatar] 잘못된 아바타 번호입니다.");

            return false;
        }

        // 선택한 Material 연결 확인
        if (avatarMaterials[selectedIndex] == null)
        {
            Debug.LogError(
                $"[Avatar] Material {selectedIndex} 연결 누락");

            return false;
        }

        // 기존 고양이 외형만 변경
        catRenderer.sharedMaterial =
            avatarMaterials[selectedIndex];

        Debug.Log(
            $"[Avatar] 외형 적용 완료: avatar_{selectedIndex}" +
            $" / {avatarMaterials[selectedIndex].name}");

        return true;
    }
}
