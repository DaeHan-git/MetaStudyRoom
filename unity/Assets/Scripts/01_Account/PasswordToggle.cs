
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class PasswordToggle : MonoBehaviour
{
    [SerializeField] private TMP_InputField passwordInput;
    [SerializeField] private Image toggleIcon;

    [SerializeField] private Sprite eyeOpen;
    [SerializeField] private Sprite eyeClosed;

    private bool isPasswordVisible = false;

    private void Start()
    {
        ApplyPasswordVisibility();
    }

    public void TogglePassword()
    {
        isPasswordVisible = !isPasswordVisible;
        ApplyPasswordVisibility();
    }

    private void ApplyPasswordVisibility()
    {
        if (isPasswordVisible)
        {
            passwordInput.contentType =
                TMP_InputField.ContentType.Standard;

            toggleIcon.sprite = eyeOpen;
        }
        else
        {
            passwordInput.contentType =
                TMP_InputField.ContentType.Password;

            toggleIcon.sprite = eyeClosed;
        }

        passwordInput.ForceLabelUpdate();
    }
}
