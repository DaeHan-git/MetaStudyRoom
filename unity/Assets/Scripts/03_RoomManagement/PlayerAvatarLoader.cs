using UnityEngine;

public class PlayerAvatarLoader : MonoBehaviour
{
    [Header("기존 고양이 외형만 연결 (Player 전체 X)")]
    [SerializeField] private GameObject defaultCat;

    [Header("아바타 선택 UI 순서와 동일하게 4개 연결")]
    [SerializeField] private GameObject[] avatarModels = new GameObject[4];

    // 기존 코드나 Inspector에서 호출하는 경우에도 사용할 수 있습니다.
    public void ApplySelectedAvatar()
    {
        TryApplySelectedAvatar(PlayerPrefs.GetInt("SelectedAvatarIndex", 0));
    }

    public bool TryApplySelectedAvatar(int selectedIndex)
    {
        if (defaultCat == null || avatarModels == null ||
            avatarModels.Length != 4 || selectedIndex < 0 ||
            selectedIndex >= avatarModels.Length)
        {
            Debug.LogError("[Avatar] 기본 고양이와 아바타 4개를 연결해 주세요.", this);
            return false;
        }

        // Player 자신이나 조상 오브젝트를 꺼 버리지 않도록 검사합니다.
        if (transform == defaultCat.transform ||
            transform.IsChildOf(defaultCat.transform) ||
            !defaultCat.transform.IsChildOf(transform))
        {
            Debug.LogError("[Avatar] Default Cat은 Player 아래의 외형 오브젝트여야 합니다.", this);
            return false;
        }

        for (int i = 0; i < avatarModels.Length; i++)
        {
            GameObject model = avatarModels[i];
            if (model == null || model.transform == transform ||
                !model.transform.IsChildOf(transform) ||
                model == defaultCat || model.transform.IsChildOf(defaultCat.transform) ||
                defaultCat.transform.IsChildOf(model.transform))
            {
                Debug.LogError($"[Avatar] Avatar Models Element {i} 연결을 확인해 주세요.", this);
                return false;
            }

            for (int j = 0; j < i; j++)
            {
                if (model == avatarModels[j] ||
                    model.transform.IsChildOf(avatarModels[j].transform) ||
                    avatarModels[j].transform.IsChildOf(model.transform))
                {
                    Debug.LogError("[Avatar] 모델 4개는 서로 독립된 오브젝트여야 합니다.", this);
                    return false;
                }
            }
        }

        defaultCat.SetActive(false);
        for (int i = 0; i < avatarModels.Length; i++)
            avatarModels[i].SetActive(i == selectedIndex);

        Debug.Log($"[Avatar] 적용 완료: {selectedIndex} / {avatarModels[selectedIndex].name}", this);
        return true;
    }
}
