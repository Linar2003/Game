using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(Collider))]

public class FallingObject : MonoBehaviour
{
    [Header("��������� �������")]
    [Tooltip("������, ���� ������� ������ ����� ���������")]
    public float destroyHeight = -20f;

    [HideInInspector] public ObjectSpawner owner;

    private Rigidbody rb;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();

        // ��������� ������ ��� ����������� �������
        rb.useGravity = true;
        rb.linearDamping = 0.1f;
        rb.angularDamping = 0.5f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
    }

    void Update()
    {
        if (transform.position.y < destroyHeight)
        {
            if (owner != null) owner.RemoveObject(gameObject);
            Destroy(gameObject);
        }
    }
}
