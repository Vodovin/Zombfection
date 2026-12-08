using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

public class DetectPlayerDoor : NetworkBehaviour
{
    [SerializeField] private AudioClip openCloseSound; // Sonido al abrir puerta
    public Animator animator;
    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player")) // Verifica si el jugador se acerca a la puerta
        {
            PlayerController player = other.GetComponent<PlayerController>();
            animator.SetBool("Open", true);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player")) // Verifica si el jugador se aleja de la puerta
        {
            PlayerController player = other.GetComponent<PlayerController>();
            animator.SetBool("Open", false);
        }
    }
}

