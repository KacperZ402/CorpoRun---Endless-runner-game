using UnityEngine;
using UnityEngine.EventSystems;

// Strzałka na ekranie – reaguje od razu przy dotknięciu (nie przy puszczeniu).
public class ControlButton : MonoBehaviour, IPointerDownHandler
{
    public enum ControlAction { Left, Right, Jump, Slide }

    [SerializeField] private ControlAction action;
    [SerializeField] private PlayerMovement player;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (player == null) return;

        switch (action)
        {
            case ControlAction.Left: player.MoveLeft(); break;
            case ControlAction.Right: player.MoveRight(); break;
            case ControlAction.Jump: player.Jump(); break;
            case ControlAction.Slide: player.Slide(); break;
        }
    }
}