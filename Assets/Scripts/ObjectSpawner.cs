using UnityEngine;
using System.Collections.Generic;

public class ObjectSpawner : MonoBehaviour
{
    [Header("Настройки спавна")]
    [Tooltip("Префаб объекта, который будет падать")]
    public List<GameObject> PrefabObjects = new List<GameObject>();

    [Tooltip("Интервал между спавнами (сек)")]
    public float spawnInterval = 1.5f;

    [Tooltip("Случайный разброс интервала")]
    public float spawnIntervalVariation = 0.5f;

    [Header("Зона спавна — прямоугольник (коридор)")]
    [Tooltip("Половина ширины коридора по оси X")]
    public float halfWidth = 2f;

    [Tooltip("Половина длины коридора по оси Z")]
    public float halfLength = 8f;

    [Tooltip("Высота появления объектов относительно спавнера")]
    public float spawnHeight = 10f;

    [Header("Ограничения")]
    [Tooltip("Максимум одновременно существующих объектов")]
    public int maxObjects = 30;

    [Tooltip("Автоматически удалять объекты, упавшие ниже этой высоты")]
    public float destroyHeight = -20f;

    [Header("Случайный масштаб (опционально)")]
    public bool randomizeScale = false;
    public Vector2 scaleRange = new Vector2(0.8f, 1.3f);

    private float timer;
    private List<GameObject> activeObjects = new List<GameObject>();

    void Start()
    {
        timer = spawnInterval;
    }

    void Update()
    {
        
        activeObjects.RemoveAll(obj => obj == null);

        timer -= Time.deltaTime;
        if (timer <= 0f && activeObjects.Count < maxObjects)
        {
            SpawnObject();
            timer = spawnInterval + Random.Range(-spawnIntervalVariation, spawnIntervalVariation);
        }
    }

    void SpawnObject()
    {
        if (PrefabObjects == null)
        {
            Debug.LogWarning("Не назначен префаб для спавна!");
            return;
        }

        
        float offsetX = Random.Range(-halfWidth, halfWidth);
        float offsetZ = Random.Range(-halfLength, halfLength);
        Vector3 spawnPos = transform.position + new Vector3(offsetX, spawnHeight, offsetZ);

        int RandomIndex = Random.Range(0, PrefabObjects.Count);
        GameObject obj = Instantiate(PrefabObjects[RandomIndex], spawnPos, Quaternion.identity);

        obj.transform.rotation = Quaternion.Euler(
           Random.Range(0f, 360f),
           Random.Range(0f, 360f),
           Random.Range(0f, 360f)
       );

        // Случайный масштаб
        if (randomizeScale)
        {
            float s = Random.Range(scaleRange.x, scaleRange.y);
            obj.transform.localScale = Vector3.one * s;
        }

        // Добавляем компонент для автоудаления, если его нет
        if (obj.GetComponent<FallingObject>() == null)
        {
            obj.AddComponent<FallingObject>();
        }

        FallingObject fo = obj.GetComponent<FallingObject>();
        fo.destroyHeight = destroyHeight;
        fo.owner = this;

        activeObjects.Add(obj);
    }

    public void RemoveObject(GameObject obj)
    {
        activeObjects.Remove(obj);
    }

    void OnDrawGizmosSelected()
    {
        Vector3 center = transform.position + Vector3.up * spawnHeight;

        // Контур зоны спавна
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(center, new Vector3(halfWidth * 2f, 0.1f, halfLength * 2f));

        // Вертикальные линии по углам — чтобы видеть «столб» коридора
        Vector3[] corners = new Vector3[4]
        {
            new Vector3(-halfWidth, 0, -halfLength),
            new Vector3( halfWidth, 0, -halfLength),
            new Vector3( halfWidth, 0,  halfLength),
            new Vector3(-halfWidth, 0,  halfLength),
        };

        Gizmos.color = new Color(1f, 1f, 0f, 0.4f);
        foreach (var c in corners)
        {
            Vector3 worldBottom = transform.position + new Vector3(c.x, 1, c.z);
            Vector3 worldTop = transform.position + new Vector3(c.x, spawnHeight, c.z);
            Gizmos.DrawLine(worldTop, worldBottom);
        }

        // Плоскость «земли» уничтожения
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(
            new Vector3(transform.position.x, 1, transform.position.z),
            new Vector3(halfWidth * 2f, 0.5f, halfLength * 2f)
        );
    }

}
