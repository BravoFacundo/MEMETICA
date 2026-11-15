using UnityEngine;
using UnityEngine.EventSystems;

// A MemeDex cell's mouse (MemeDexView makes it on each unlocked cell): hover, out, click. Only these: scrolling and
// dragging over it still reach the window's scroll (an EventTrigger would take them).
public class MemeDexCell : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    public System.Action entered, exited, clicked;

    public void OnPointerEnter(PointerEventData eventData) => entered?.Invoke();
    public void OnPointerExit(PointerEventData eventData) => exited?.Invoke();
    public void OnPointerClick(PointerEventData eventData) => clicked?.Invoke();
}
