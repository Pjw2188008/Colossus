using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Text-only focus ornaments for mouse and keyboard navigation.
public class LobbyTitleButtonFocus : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    private Button button;
    private TextMeshProUGUI left, right;
    private bool hovered, selected;
    private float opacity;

    public void Initialize(TextMeshProUGUI leftMark, TextMeshProUGUI rightMark)
    {
        button = GetComponent<Button>();
        left = leftMark;
        right = rightMark;
        left.alpha = right.alpha = 0;
    }

    public void OnPointerEnter(PointerEventData eventData) { hovered = true; }
    public void OnPointerExit(PointerEventData eventData) { hovered = false; }
    public void OnSelect(BaseEventData eventData) { selected = true; }
    public void OnDeselect(BaseEventData eventData) { selected = false; }

    private void Update()
    {
        if (left == null || right == null || button == null)
            return;
        bool focused = button.IsInteractable() && (hovered || selected);
        opacity = Mathf.MoveTowards(opacity, focused ? 1 : 0, Time.unscaledDeltaTime * 7);
        left.alpha = right.alpha = opacity;
    }

    private void OnDisable()
    {
        hovered = selected = false;
        opacity = 0;
        if (left != null) left.alpha = 0;
        if (right != null) right.alpha = 0;
    }
}
