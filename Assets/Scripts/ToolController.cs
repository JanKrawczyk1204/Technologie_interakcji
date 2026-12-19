using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class ToolController : MonoBehaviour
{
    public enum ToolMode { Food = 0, Predator = 1, Eraser = 2 }

    public BoidsManager boidsManager;
    public Camera mainCamera;
    public ToolMode currentTool = ToolMode.Food;
    public float spawnDistance = 15f;

    public void SelectFood() => currentTool = ToolMode.Food;
    public void SelectPredator() => currentTool = ToolMode.Predator;
    public void SelectEraser() => currentTool = ToolMode.Eraser;

    void Update()
    {
        var mouse = Mouse.current;
        if (mouse == null || Time.timeScale == 0f) return;

        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame)
                SelectFood();
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame)
                SelectPredator();
            if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame)
                SelectEraser();
        }

        // Ignoruj kliknięcia na przyciski UI
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;

        if (mouse.leftButton.wasPressedThisFrame)
        {
            Ray ray = mainCamera.ScreenPointToRay(mouse.position.ReadValue());
            Vector3 targetPos = ray.GetPoint(spawnDistance);

            switch (currentTool)
            {
                case ToolMode.Food:
                    boidsManager.SpawnFood(targetPos);
                    break;
                case ToolMode.Predator:
                    boidsManager.SpawnPredator(targetPos);
                    break;
                case ToolMode.Eraser:
                    boidsManager.RemoveNearestStimulus(targetPos, 5f);
                    break;
            }
        }
    }
}