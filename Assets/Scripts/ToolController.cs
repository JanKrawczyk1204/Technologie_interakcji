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
    public float eraserRayRadius = 3.5f;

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

            switch (currentTool)
            {
                case ToolMode.Food:
                    boidsManager.SpawnFood(ray.GetPoint(spawnDistance));
                    break;
                case ToolMode.Predator:
                    boidsManager.SpawnPredator(ray.GetPoint(spawnDistance));
                    break;
                case ToolMode.Eraser:
                    EraseAlongRay(ray, eraserRayRadius);
                    break;
            }
        }
    }

    void EraseAlongRay(Ray ray, float hitRadius)
    {
        // Usuń drapieżniki znajdujące się w promieniu od linii celowania (niezależnie od odległości od kamery)
        for (int i = boidsManager.activePredators.Count - 1; i >= 0; i--)
        {
            var pd = boidsManager.activePredators[i];
            if (pd.transform == null)
            {
                boidsManager.activePredators.RemoveAt(i);
                continue;
            }

            if (DistanceToRay(ray, pd.transform.position) <= hitRadius)
            {
                Destroy(pd.transform.gameObject);
                boidsManager.activePredators.RemoveAt(i);
            }
        }

        // Usuń pokarm znajdujący się w promieniu od linii celowania
        for (int i = boidsManager.activeFoods.Count - 1; i >= 0; i--)
        {
            var food = boidsManager.activeFoods[i];
            if (food == null)
            {
                boidsManager.activeFoods.RemoveAt(i);
                continue;
            }

            if (DistanceToRay(ray, food.position) <= hitRadius)
            {
                Destroy(food.gameObject);
                boidsManager.activeFoods.RemoveAt(i);
            }
        }
    }

    float DistanceToRay(Ray ray, Vector3 point)
    {
        Vector3 toPoint = point - ray.origin;
        float proj = Vector3.Dot(toPoint, ray.direction);
        if (proj < 0f) return float.MaxValue; // Za kamerą
        Vector3 closest = ray.origin + ray.direction * proj;
        return Vector3.Distance(point, closest);
    }
}