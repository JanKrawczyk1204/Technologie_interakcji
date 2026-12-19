using System.Collections.Generic;
using UnityEngine;

public class BoidsManager : MonoBehaviour
{
    [Header("Prefaby")]
    public GameObject fishPrefab;
    public GameObject foodPrefab;
    public GameObject predatorPrefab;

    [Header("Strefa symulacji")]
    public Transform groundPlane;
    public float waterHeight = 25f;
    public Vector3 boundsCenter = new Vector3(0f, 12f, 0f);
    public Vector3 boundsSize = new Vector3(40f, 20f, 40f);
    public LayerMask obstacleLayer;

    [Header("Parametry ławicy (suwaki UI)")]
    [Range(0, 1500)] public int targetFishCount = 500;
    [Range(0f, 5f)] public float separationWeight = 1.8f;
    [Range(0f, 5f)] public float alignmentWeight = 1.2f;
    [Range(0f, 5f)] public float cohesionWeight = 1.0f;
    [Range(1f, 15f)] public float neighborRadius = 4.0f;
    [Range(1f, 20f)] public float maxSpeed = 8.0f;
    [Range(0f, 10f)] public float fearWeight = 5.0f;

    [Header("Parametry dodatkowe")]
    public float separationRadius = 1.5f;
    public float maxSteerForce = 20f;
    public float boundsWeight = 12f;
    public float obstacleAvoidRadius = 0.6f;
    public float obstacleAvoidDistance = 4.5f;
    public float foodWeight = 3.5f;
    public float foodDetectRadius = 10f;
    public float predatorSpeed = 10.5f;
    public float predatorEatRadius = 1.4f;
    public float predatorEatCooldown = 0.6f;

    // Dane agentów (Object Pool)
    private const int MAX_POOL_SIZE = 1500;
    private Transform[] fishTransforms = new Transform[MAX_POOL_SIZE];
    private Vector3[] positions = new Vector3[MAX_POOL_SIZE];
    private Vector3[] velocities = new Vector3[MAX_POOL_SIZE];
    private int activeFishCount = 0;

    // Spatial Hashing (siatka 3D)
    private Dictionary<Vector3Int, List<int>> grid = new Dictionary<Vector3Int, List<int>>(2048);
    private Stack<List<int>> listPool = new Stack<List<int>>(2048);

    // Bufor kolizji bez alokacji pamięci
    private Collider[] obstacleBuffer = new Collider[8];

    // Pokarm i drapieżniki
    public readonly List<Transform> activeFoods = new List<Transform>();
    public readonly List<PredatorData> activePredators = new List<PredatorData>();

    public class PredatorData
    {
        public Transform transform;
        public Vector3 velocity;
        public float eatCooldown;
    }

    public int ActiveFishCount => activeFishCount;
    public int ActivePredatorCount => activePredators.Count;

    void Start()
    {
        SyncBoundsWithPlane();
        InitializePool();
        SetFishCount(targetFishCount);
    }

    void SyncBoundsWithPlane()
    {
        if (groundPlane == null) return;

        if (groundPlane.TryGetComponent<Renderer>(out var rend))
        {
            Bounds b = rend.bounds;
            boundsSize = new Vector3(b.size.x, waterHeight, b.size.z);
            boundsCenter = new Vector3(b.center.x, b.max.y + waterHeight * 0.5f, b.center.z);
        }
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
        targetFishCount = Mathf.Clamp(count, 0, MAX_POOL_SIZE);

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

        while (activeFishCount > targetFishCount)
        {
            activeFishCount--;
            fishTransforms[activeFishCount].gameObject.SetActive(false);
        }
    }

    void EatFishAt(int index)
    {
        if (index < 0 || index >= activeFishCount) return;

        int lastIdx = activeFishCount - 1;
        fishTransforms[index].gameObject.SetActive(false);

        if (index != lastIdx)
        {
            Transform eatenTransform = fishTransforms[index];
            fishTransforms[index] = fishTransforms[lastIdx];
            fishTransforms[lastIdx] = eatenTransform;

            positions[index] = positions[lastIdx];
            velocities[index] = velocities[lastIdx];
        }

        activeFishCount--;
        targetFishCount = activeFishCount;
    }

    public void SpawnFood(Vector3 pos)
    {
        pos = ClampToBounds(pos, 0.5f);
        GameObject f = Instantiate(foodPrefab, pos, Quaternion.identity);
        activeFoods.Add(f.transform);
    }

    public void SpawnPredator(Vector3 pos)
    {
        pos = ClampToBounds(pos, 1.5f);
        GameObject p = Instantiate(predatorPrefab, pos, Quaternion.identity);
        activePredators.Add(new PredatorData
        {
            transform = p.transform,
            velocity = Random.onUnitSphere * predatorSpeed * 0.5f,
            eatCooldown = 0f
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

        SyncBoundsWithPlane();
        UpdateFoods(dt);
        UpdatePredators(dt);
        RebuildSpatialGrid();
        UpdateBoids(dt);
    }

    Vector3 ClampToBounds(Vector3 pos, float margin)
    {
        Vector3 half = boundsSize * 0.5f - Vector3.one * margin;
        pos.x = Mathf.Clamp(pos.x, boundsCenter.x - half.x, boundsCenter.x + half.x);
        pos.y = Mathf.Clamp(pos.y, boundsCenter.y - half.y, boundsCenter.y + half.y);
        pos.z = Mathf.Clamp(pos.z, boundsCenter.z - half.z, boundsCenter.z + half.z);
        return pos;
    }

    void ResolveObstacleCollision(ref Vector3 pos, ref Vector3 vel, float bodyRadius)
    {
        int count = Physics.OverlapSphereNonAlloc(pos, bodyRadius, obstacleBuffer, obstacleLayer);
        for (int i = 0; i < count; i++)
        {
            Collider col = obstacleBuffer[i];
            if (col == null) continue;

            Vector3 closest = col.ClosestPoint(pos);
            Vector3 diff = pos - closest;
            float dist = diff.magnitude;

            Vector3 normal;
            if (dist > 0.001f)
            {
                normal = diff / dist;
            }
            else
            {
                normal = (pos - col.bounds.center).normalized;
                if (normal.sqrMagnitude < 0.01f) normal = Vector3.up;
            }

            pos = closest + normal * (bodyRadius + 0.08f);

            float dot = Vector3.Dot(vel, normal);
            if (dot < 0f)
                vel -= normal * (dot * 1.4f);
        }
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

            Vector3 offset = pos - boundsCenter;
            float margin = 2.5f;
            if (Mathf.Abs(offset.x) > halfBounds.x - margin) accel.x -= Mathf.Sign(offset.x) * boundsWeight;
            if (Mathf.Abs(offset.y) > halfBounds.y - margin) accel.y -= Mathf.Sign(offset.y) * boundsWeight;
            if (Mathf.Abs(offset.z) > halfBounds.z - margin) accel.z -= Mathf.Sign(offset.z) * boundsWeight;

            if (vel.sqrMagnitude > 0.01f && Physics.SphereCast(pos, obstacleAvoidRadius, vel.normalized, out RaycastHit hit, obstacleAvoidDistance, obstacleLayer))
            {
                float urgency = 1f - (hit.distance / obstacleAvoidDistance);
                accel += hit.normal * (boundsWeight * (1.5f + urgency * 3f));
            }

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

            Vector3 clampedPos = ClampToBounds(pos, 0.4f);
            if (clampedPos.x != pos.x) vel.x = -vel.x * 0.6f;
            if (clampedPos.y != pos.y) vel.y = -vel.y * 0.6f;
            if (clampedPos.z != pos.z) vel.z = -vel.z * 0.6f;
            pos = clampedPos;

            ResolveObstacleCollision(ref pos, ref vel, 0.35f);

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
            if (p.y > 0.5f) p.y -= 0.4f * dt;
            activeFoods[i].position = ClampToBounds(p, 0.4f);
        }
    }

    void UpdatePredators(float dt)
    {
        Vector3 halfBounds = boundsSize * 0.5f;
        float eatRadius2 = predatorEatRadius * predatorEatRadius;

        for (int i = activePredators.Count - 1; i >= 0; i--)
        {
            PredatorData pd = activePredators[i];
            if (pd.transform == null)
            {
                activePredators.RemoveAt(i);
                continue;
            }

            if (pd.eatCooldown > 0f)
                pd.eatCooldown -= dt;

            Vector3 pos = pd.transform.position;
            Vector3 target = boundsCenter;
            int closestFishIdx = -1;
            float bestDist2 = float.MaxValue;

            for (int f = 0; f < activeFishCount; f++)
            {
                float d2 = (positions[f] - pos).sqrMagnitude;
                if (d2 < bestDist2)
                {
                    bestDist2 = d2;
                    target = positions[f];
                    closestFishIdx = f;
                }
            }

            // Zjadanie najbliższej ryby po dotarciu na odległość predatorEatRadius
            if (closestFishIdx != -1 && bestDist2 <= eatRadius2 && pd.eatCooldown <= 0f)
            {
                EatFishAt(closestFishIdx);
                pd.eatCooldown = predatorEatCooldown;
            }

            Vector3 steer = (target - pos).normalized * predatorSpeed;

            for (int j = 0; j < activePredators.Count; j++)
            {
                if (i == j || activePredators[j].transform == null) continue;
                Vector3 away = pos - activePredators[j].transform.position;
                float dist = away.magnitude;
                if (dist < 4.5f)
                {
                    if (dist < 0.01f) away = Random.onUnitSphere;
                    steer += away.normalized * (predatorSpeed * 2.5f * (1f - dist / 4.5f));
                }
            }

            if (pd.velocity.sqrMagnitude > 0.01f && Physics.SphereCast(pos, 1.0f, pd.velocity.normalized, out RaycastHit hit, 5.5f, obstacleLayer))
            {
                steer += hit.normal * (predatorSpeed * 3.5f);
            }

            Vector3 off = pos - boundsCenter;
            if (Mathf.Abs(off.x) > halfBounds.x - 2f) steer.x -= Mathf.Sign(off.x) * predatorSpeed * 2f;
            if (Mathf.Abs(off.y) > halfBounds.y - 2f) steer.y -= Mathf.Sign(off.y) * predatorSpeed * 2f;
            if (Mathf.Abs(off.z) > halfBounds.z - 2f) steer.z -= Mathf.Sign(off.z) * predatorSpeed * 2f;

            Vector3 desiredVel = steer.normalized * predatorSpeed;
            pd.velocity = Vector3.Lerp(pd.velocity, desiredVel, dt * 3f);

            pos += pd.velocity * dt;

            Vector3 clamped = ClampToBounds(pos, 1.0f);
            if (clamped.x != pos.x) pd.velocity.x = -pd.velocity.x * 0.7f;
            if (clamped.y != pos.y) pd.velocity.y = -pd.velocity.y * 0.7f;
            if (clamped.z != pos.z) pd.velocity.z = -pd.velocity.z * 0.7f;
            pos = clamped;

            ResolveObstacleCollision(ref pos, ref pd.velocity, 0.9f);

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