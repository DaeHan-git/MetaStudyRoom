
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class RoomMapDisplay : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private Image mapImage;
    [SerializeField] private TMP_Text mapNameText;

    [Header("맵 이미지")]
    [SerializeField] private Sprite cafeImage;
    [SerializeField] private Sprite libraryImage;
    [SerializeField] private Sprite schoolImage;

    public void SetMap(string mapId)
    {
        switch (mapId)
        {
            case "cafe":
                mapImage.sprite = cafeImage;
                mapNameText.text = "카페";
                break;

            case "library":
                mapImage.sprite = libraryImage;
                mapNameText.text = "도서관";
                break;

            case "school":
                mapImage.sprite = schoolImage;
                mapNameText.text = "학교";
                break;

            default:
                mapImage.sprite = null;
                mapNameText.text = "맵 미선택";
                break;
        }
    }
}
