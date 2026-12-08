using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.Serialization;

public class TapButton : MonoBehaviour, IPointerClickHandler
{
    [SerializeField, FormerlySerializedAs("OnTap")]
    private UnityEvent onTap;

    public event UnityAction OnTap
    {
        add => onTap.AddListener(value);
        remove => onTap.RemoveListener(value);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        // 같은 오브젝트의 Button이 비활성(interactable = false)이면 무시
        if (TryGetComponent<UnityEngine.UI.Selectable>(out var selectable) && !selectable.IsInteractable())
        {
            return;
        }

        onTap.Invoke();
    }
}
