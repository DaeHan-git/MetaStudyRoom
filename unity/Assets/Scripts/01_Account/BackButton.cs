using UnityEngine;

public class BackButton : MonoBehaviour
{
    [SerializeField] private GameObject currentPanel;
    [SerializeField] private GameObject previousPanel;

    public void GoBack()
    {
        currentPanel.SetActive(false);
        previousPanel.SetActive(true);
    }
}