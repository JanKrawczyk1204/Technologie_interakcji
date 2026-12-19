using System.Collections.Generic;
using UnityEngine;

public class BoidsManager : MonoBehaviour
{
    [Header("Prefaby")]
    public GameObject fishPrefab;
    public GameObject foodPrefab;
    public GameObject predatorPrefab;

    [Header("Strefa symulacji")]
    public Vector3 boundsCenter = new Vector3(0f, 12f, 0f);
    public Vector3 boundsSize = new Vector3(40f, 20f, 40f);
    public LayerMask obstacleLayer;

    [Header("Parametry ławicy (suwaki UI)")]
    [Range(50, 1500)] public int targetFishCount = 500;
    [Range(0f, 5f)] public float separationWeight = 1.8f;
    [Range(0f, 5f)] public float alignmentWeight = 1.2f;
    [Range(0f, 5f)] public float cohesionWeight = 1.0f;
    [Range(1f, 15f)] public float neighborRadius = 4.0f;
    [Range(1f, 20f)] public float maxSpeed = 8.0f;
    [Range(0f, 10f)] public float fearWeight = 5.0f;

    [Header("Parametry dodatkowe")]
    public float separationRadius = 1.5f;
    public float maxSteerForce = 12f;
    public float boundsWeight = 4f;
    public float foodWeight = 3.5f;
    public float foodDetectRadius = 10f;
    public float predatorSpeed = 10.5f;
    public float predatorLifetime = 20f;

    // Dane agentów (Object Pool)
    private const int MAX_POOL_SIZE = 1500;
    private Transform[] fishTransforms = new Transform[MAX_POOL_SIZE];
    private Vector3[] positions = new Vector3[MAX_POOL_SIZE];
    private Vector3[] velocities = new Vector3[MAX_POOL_SIZE];
    private int activeFishCount = 0;

    // Spatial Hashing (siatka 3D)
    private Dictionary<Vector3Int, List<int>> grid = new Dictionary<Vector3Int, List<int>>(2048);
    private Stack<List<int>> listPool = new Stack<List<int>>(2048);

    // Pokarm i drapieżniki
    public readonly List<Transform> activeFoods = new List<Transform>();
    public readonly List<PredatorData> activePredators = new List<PredatorData>();

    public class PredatorData
    {
        public Transform transform;
        public Vector3 velocity;
        public float timeLeft;
    }

    public int ActiveFishCount => activeFishCount;
    public int ActivePredatorCount => activePredators.Count;

    void Start()
    {
        InitializePool();
        SetFishCount(targetFishCount);
    }

    void InitializePool()
    {
        for (int i = 0; i < MAX_POOL_SIZE; i++)
        {
            GameObject go = Instantiate(fishPrefab, transform);
            go.SetActive(false);
            fishTransforms[i] = go.transform;
        }
    }

    public void SetFishCount(int count)
    {
        targetFishCount = Mathf.Clamp(count, 50, MAX_POOL_SIZE);

        // Aktywuj nowe z puli
        while (activeFishCount < targetFishCount)
        {
            int idx = activeFishCount;
            Vector3 randomPos = boundsCenter + new Vector3(
                Random.Range(-boundsSize.x * 0.4f, boundsSize.x * 0.4f),
                Random.Range(-boundsSize.y * 0.4f, boundsSize.y * 0.4f),
                Random.Range(-boundsSize.z * 0.4f, boundsSize.z * 0.4f)
            );
            positions[idx] = randomPos;
            velocities[idx] = Random.onUnitSphere * (maxSpeed * 0.6f);
            fishTransforms[idx].position = randomPos;
            fishTransforms[idx].gameObject.SetActive(true);
            activeFishCount++;
        }

        // Dezaktywuj nadmiarowe (bez Destroy!)
        while (activeFishCount > targetFishCount)
        {
            activeFishCount--;
            fishTransforms[activeFishCount].gameObject.SetActive(false);
        }
    }

    public void SpawnFood(Vector3 pos)
    {
        GameObject f = Instantiate(foodPrefab, pos, Quaternion.identity);
        activeFoods.Add(f.transform);
    }

    public void SpawnPredator(Vector3 pos)
    {
        GameObject p = Instantiate(predatorPrefab, pos, Quaternion.identity);
        activePredators.Add(new PredatorData
        {
            transform = p.transform,
            velocity = Random.onUnitSphere * predatorSpeed * 0.5f,
            timeLeft = predatorLifetime
        });
    }

    public void RemoveNearestStimulus(Vector3 pos, float radius = 4f)
    {
        for (int i = activeFoods.Count - 1; i >= 0; i--)
        {
            if (activeFoods[i] == null || Vector3.Distance(activeFoods[i].position, pos) <= radius)
            {
                if (activeFoods[i] != null) Destroy(activeFoods[i].gameObject);
                activeFoods.RemoveAt(i);
            }
        }
        for (int i = activePredators.Count - 1; i >= 0; i--)
        {
            if (activePredators[i].transform == null || Vector3.Distance(activePredators[i].transform.position, pos) <= radius)
            {
                if (activePredators[i].transform != null) Destroy(activePredators[i].transform.gameObject);
                activePredators.RemoveAt(i);
            }
        }
    }

    public void ResetSimulation()
    {
        foreach (var f in activeFoods) if (f != null) Destroy(f.gameObject);
        activeFoods.Clear();

        foreach (var p in activePredators) if (p.transform != null) Destroy(p.transform.gameObject);
        activePredators.Clear();

        separationWeight = 1.8f;
        alignmentWeight = 1.2f;
        cohesionWeight = 1.0f;
        neighborRadius = 4.0f;
        maxSpeed = 8.0f;
        fearWeight = 5.0f;
        SetFishCount(500);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        UpdateFoods(dt);
        UpdatePredators(dt);
        RebuildSpatialGrid();
        UpdateBoids(dt);
    }

    Vector3Int GetCellCoord(Vector3 pos, float cellSize)
    {
        return new Vector3Int(
            Mathf.FloorToInt(pos.x / cellSize),
            Mathf.FloorToInt(pos.y / cellSize),
            Mathf.FloorToInt(pos.z / cellSize)
        );
    }

    void RebuildSpatialGrid()
    {
        foreach (var list in grid.Values)
        {
            list.Clear();
            listPool.Push(list);
        }
        grid.Clear();

        float cellSize = Mathf.Max(1f, neighborRadius);
        for (int i = 0; i < activeFishCount; i++)
        {
            Vector3Int cell = GetCellCoord(positions[i], cellSize);
            if (!grid.TryGetValue(cell, out var list))
            {
                list = listPool.Count > 0 ? listPool.Pop() : new List<int>(16);
                grid[cell] = list;
            }
            list.Add(i);
        }
    }

    void UpdateBoids(float dt)
    {
        float cellSize = Mathf.Max(1f, neighborRadius);
        float neighborR2 = neighborRadius * neighborRadius;
        float sepR2 = separationRadius * separationRadius;
        Vector3 halfBounds = boundsSize * 0.5f;

        for (int i = 0; i < activeFishCount; i++)
        {
            Vector3 pos = positions[i];
            Vector3 vel = velocities[i];
            Vector3Int myCell = GetCellCoord(pos, cellSize);

            Vector3 sepForce = Vector3.zero;
            Vector3 aliForce = Vector3.zero;
            Vector3 cohCenter = Vector3.zero;
            int neighborCount = 0;

            // Przeszukuj tylko 27 sąsiednich komórek siatki (złożoność ~O(n))
            for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                    for (int z = -1; z <= 1; z++)
                    {
                        Vector3Int key = new Vector3Int(myCell.x + x, myCell.y + y, myCell.z + z);
                        if (!grid.TryGetValue(key, out var cellList)) continue;

                        for (int jIdx = 0; jIdx < cellList.Count; jIdx++)
                        {
                            int j = cellList[jIdx];
                            if (i == j) continue;

                            Vector3 diff = pos - positions[j];
                            float d2 = diff.sqrMagnitude;
                            if (d2 > neighborR2 || d2 < 0.0001f) continue;

                            if (d2 < sepR2)
                                sepForce += diff / d2;

                            aliForce += velocities[j];
                            cohCenter += positions[j];
                            neighborCount++;
                        }
                    }

            Vector3 accel = Vector3.zero;

            if (neighborCount > 0)
            {
                accel += sepForce.normalized * separationWeight;
                accel += ((aliForce / neighborCount).normalized * maxSpeed - vel) * alignmentWeight * 0.25f;
                Vector3 toCenter = (cohCenter / neighborCount) - pos;
                accel += toCenter.normalized * cohesionWeight;
            }

            // Granice strefy symulacji
            Vector3 offset = pos - boundsCenter;
            if (Mathf.Abs(offset.x) > halfBounds.x - 2f) accel.x -= Mathf.Sign(offset.x) * boundsWeight;
            if (Mathf.Abs(offset.y) > halfBounds.y - 2f) accel.y -= Mathf.Sign(offset.y) * boundsWeight;
            if (Mathf.Abs(offset.z) > halfBounds.z - 2f) accel.z -= Mathf.Sign(offset.z) * boundsWeight;

            // Unikanie przeszkód (Raycast)
            if (vel.sqrMagnitude > 0.01f && Physics.Raycast(pos, vel.normalized, out RaycastHit hit, 3.5f, obstacleLayer))
            {
                accel += hit.normal * (boundsWeight * 3f);
            }

            // Przyciąganie do pokarmu
            for (int f = activeFoods.Count - 1; f >= 0; f--)
            {
                Transform food = activeFoods[f];
                if (food == null) continue;
                Vector3 toFood = food.position - pos;
                float dist = toFood.magnitude;
                if (dist < 0.7f)
                {
                    Destroy(food.gameObject);
                    activeFoods.RemoveAt(f);
                }
                else if (dist < foodDetectRadius)
                {
                    accel += toFood.normalized * foodWeight;
                }
            }

            // Ucieczka przed drapieżnikiem
            for (int p = 0; p < activePredators.Count; p++)
            {
                Vector3 away = pos - activePredators[p].transform.position;
                float dist = away.magnitude;
                if (dist < 8f && dist > 0.01f)
                {
                    accel += away.normalized * (fearWeight * (1f - dist / 8f) * 3f);
                }
            }

            accel = Vector3.ClampMagnitude(accel, maxSteerForce);
            vel += accel * dt;
            vel = Vector3.ClampMagnitude(vel, maxSpeed);
            if (vel.sqrMagnitude < 1f) vel = vel.normalized * 1f;

            pos += vel * dt;
            positions[i] = pos;
            velocities[i] = vel;

            Transform t = fishTransforms[i];
            t.position = pos;
            if (vel.sqrMagnitude > 0.01f)
                t.rotation = Quaternion.LookRotation(vel);
        }
    }

    void UpdateFoods(float dt)
    {
        for (int i = activeFoods.Count - 1; i >= 0; i--)
        {
            if (activeFoods[i] == null) { activeFoods.RemoveAt(i); continue; }
            Vector3 p = activeFoods[i].position;
            if (p.y > 0.5f) p.y -= 0.4f * dt; // Powolne opadanie pokarmu
            activeFoods[i].position = p;
        }
    }

    void UpdatePredators(float dt)
    {
        Vector3 halfBounds = boundsSize * 0.5f;
        for (int i = activePredators.Count - 1; i >= 0; i--)
        {
            PredatorData pd = activePredators[i];
            pd.timeLeft -= dt;
            if (pd.timeLeft <= 0f || pd.transform == null)
            {
                if (pd.transform != null) Destroy(pd.transform.gameObject);
                activePredators.RemoveAt(i);
                continue;
            }

            // Kieruj się do najbliższej ryby
            Vector3 pos = pd.transform.position;
            Vector3 target = boundsCenter;
            float bestDist2 = float.MaxValue;
            for (int f = 0; f < activeFishCount; f += 5)
            {
                float d2 = (positions[f] - pos).sqrMagnitude;
                if (d2 < bestDist2) { bestDist2 = d2; target = positions[f]; }
            }

            Vector3 desired = (target - pos).normalized * predatorSpeed;
            pd.velocity = Vector3.Lerp(pd.velocity, desired, dt * 2.5f);

            // Trzymaj drapieżnika w granicach
            Vector3 off = pos - boundsCenter;
            if (Mathf.Abs(off.x) > halfBounds.x) pd.velocity.x = -Mathf.Sign(off.x) * predatorSpeed * 0.5f;
            if (Mathf.Abs(off.y) > halfBounds.y) pd.velocity.y = -Mathf.Sign(off.y) * predatorSpeed * 0.5f;
            if (Mathf.Abs(off.z) > halfBounds.z) pd.velocity.z = -Mathf.Sign(off.z) * predatorSpeed * 0.5f;

            pos += pd.velocity * dt;
            pd.transform.position = pos;
            if (pd.velocity.sqrMagnitude > 0.01f)
                pd.transform.rotation = Quaternion.LookRotation(pd.velocity);
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(boundsCenter, boundsSize);
    }
}