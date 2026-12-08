using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;
using TMPro;
using UnityEngine.UI;

public class DetectPlayerCollision : NetworkBehaviour
{
    [SerializeField] private AudioClip pickupSound; // Sonido al recoger la moneda

    private NetworkManager _networkManager;
    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player")) // Verifica si el jugador tocó la moneda
        {
            PlayerController player = other.GetComponent<PlayerController>();
            if (player != null && !player.isZombie.Value) // Verifica si el jugador no es un zombie
            {
                if (IsServer)
                {
                    GameObject[] _players = GameObject.FindGameObjectsWithTag("Player");
                    for (int i = 0; i < _players.Length; i++) {
                        _players[i].GetComponent<PlayerController>().CoinsCollectedTotal.Value++;
                    }

                    player.CoinCollected(); //EL SERVER ACTUALIZA EL CONTADOR GLOBAL
                    SonidoMonedasClientRpc(transform.position);
                    DestroyCoin();
  
                }
            }
        }
    }

    void DestroyCoin()
    {
        NetworkObject.Despawn();  
    }

    [ClientRpc]
    void SonidoMonedasClientRpc(Vector3 coinPos)
    {
        AudioSource.PlayClipAtPoint(pickupSound, coinPos);
    }
}

