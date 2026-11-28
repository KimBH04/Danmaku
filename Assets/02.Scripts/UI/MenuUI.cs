using TMPro;
using UnityEngine;

public class MenuUI : MonoBehaviour
{
    [SerializeField] private TMP_Text nameText;

    private void Start()
    {
        nameText.text = AuthManager.Name;
    }

    public void LogOut()
    {
        AuthManager.LogOut();
    }
}
