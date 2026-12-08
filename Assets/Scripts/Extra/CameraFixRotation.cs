using UnityEngine;

public class CameraFixRotation : MonoBehaviour
{
    private Quaternion initialRotation;

    void Start()
    {
        // Guarda la rotación inicial de la cámara
        initialRotation = transform.rotation;
    }

    void LateUpdate()
    {
        // Mantén la rotación fija, aunque el padre rote
        transform.rotation = initialRotation;
    }
}
