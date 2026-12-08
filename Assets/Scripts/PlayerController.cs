using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

using Unity.Netcode;
using System;
using Unity.Netcode.Components;
using Unity.Collections;
using UnityEngine.UI;

public class PlayerController : NetworkBehaviour
{
    #region Propierties
    private TextMeshProUGUI coinText;

    [Header("Stats")]
    public NetworkVariable<int> CoinsCollected = new NetworkVariable<int>(default, NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
    public NetworkVariable<int> CoinsCollectedTotal = new NetworkVariable<int>();       // S:Monedas globales

    [Header("Character settings")]
    public NetworkVariable<bool> isZombie = new NetworkVariable<bool>(default, NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server); // Añadir una propiedad para el estado del jugador
    public NetworkVariable<bool> starterZombie = new NetworkVariable<bool>(default, NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server); // Estado inicial de zombie
    public string uniqueID; // Añadir una propiedad para el identificador único

    [Header("Movement Settings")]
    public float moveSpeed = 5f;                // Velocidad de movimiento
    public float zombieSpeedModifier = 0.8f;    // Modificador de velocidad para zombies
    public Animator animator;                   // Referencia al Animator
    public NetworkAnimator netAnimator;
    public Transform cameraTransform;           // Referencia a la cámara

    Vector3 _moveDirection;                     // Movimiento aplicado
    Vector2 _input;                             // Input recibido

    public Camera _camera;
    public RenderTexture _renderTexture;

    #endregion

    #region Monobehaviour
    void Start()
    {

        // Buscar el objeto "CanvasPlayer" en la escena
        GameObject canvas = GameObject.Find("CanvasPlayer");

        if (canvas != null)
        {
            // Buscar el Panel dentro del CanvasHud
            Transform panel = canvas.transform.Find("PanelHud");
            if (panel != null)
            {
                // Buscar el TextMeshProUGUI llamado "CoinsValue" dentro del Panel
                Transform coinTextTransform = panel.Find("CoinsValue");
                if (coinTextTransform != null)
                {
                    coinText = coinTextTransform.GetComponent<TextMeshProUGUI>();
                }
            }
        }


        UpdateCoinUI();
    }

    void Update()
    {
        if (!IsSpawned) return;
        if (IsClient && IsOwner)
        {
            OnCameraUpdateRpc(cameraTransform.forward, cameraTransform.right);

            if (Input.GetKeyDown(KeyCode.Y))
            {
                PlayEmoteRequestServerRpc("emote-yes");
            }

            if (Input.GetKeyDown(KeyCode.N))
            {
                PlayEmoteRequestServerRpc("emote-no");
            }

            if (Input.GetKeyDown(KeyCode.Space))
            {
                PlayEmoteRequestServerRpc("crouch");
            }
        }
            
        // Servidor autoritativo es el unico en mover a los personajes.
        if (!IsServer) return; // Solo el servidor mueve o sincroniza velocidad
        HandleAnimations();
    }

    public void FixedUpdate()
    {
        if (!IsSpawned) return;
        if (IsServer)
            MovePlayer();
    }
    #endregion

    #region NetworkBehaviour
    public override void OnNetworkSpawn()
    {
        // Para cada Owner se inicializan las variables
        if (IsOwner)
        {
            _renderTexture = new RenderTexture(256, 256, 16);
            _renderTexture.Create();
            InitializeOwner();
            CoinsCollected.OnValueChanged += OnCoinsChanged;
            _camera.gameObject.SetActive(true);
            _camera.targetTexture = _renderTexture;
            RawImage rw = GameObject.Find("CanvasPlayer").transform.Find("PanelMap").transform.GetChild(0).gameObject.GetComponent<RawImage>();
            if (rw != null)
                rw.texture = _renderTexture;
        }
            

        //LLAMAS A ONCOINSCHANGED CADA VEZ QUE LA NETWORK VARIABLE CAMBIA SU VALOR
        CoinsCollectedTotal.OnValueChanged += OnCoinsChanged;

        //ActivarCanvas();
        base.OnNetworkSpawn();
    }

    public override void OnNetworkDespawn()
    {
        if (IsOwner)
        {
            CoinsCollected.OnValueChanged -= OnCoinsChanged;
            if (_renderTexture != null && _renderTexture.IsCreated())
                _renderTexture.Release();
        }

        //LLAMAS A ONCOINSCHANGED CADA VEZ QUE LA NETWORK VARIABLE CAMBIA SU VALOR
        CoinsCollectedTotal.OnValueChanged -= OnCoinsChanged;

        base.OnNetworkDespawn();
    }
    #endregion

    #region Player methods
    #region Server time
    // Mover el jugador
    void MovePlayer()
    {
        _moveDirection.y = 0f; // Asegurarnos de que el movimiento es horizontal (sin componente Y)

        // Mover el jugador usando el Transform
        if (_moveDirection != Vector3.zero)
        {
            // Calcular la rotacion en Y basada en la direccion del movimiento
            Quaternion targetRotation = Quaternion.LookRotation(_moveDirection);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, 720f * Time.deltaTime);

            // Ajustar la velocidad si es zombie
            float adjustedSpeed = isZombie.Value ? moveSpeed * zombieSpeedModifier : moveSpeed;

            // Mover al jugador en la direccion deseada
            transform.Translate(_moveDirection * adjustedSpeed * Time.deltaTime, Space.World);
        }
    }

    // Controlar animacion de movimiento del jugador
    void HandleAnimations()
    {
        float speed = Mathf.Abs(_input.x) + Mathf.Abs(_input.y);

        if (animator != null && animator.layerCount > 0)
        {
            if (IsServer) // Solo el servidor debería controlar las animaciones sincronizadas
            {
                netAnimator.Animator.SetFloat("Speed", speed);
            }
        }
    }
    #endregion

    #region Client time
    void InitializeOwner()
    {
        GameObject player = gameObject;

        gameObject.tag = "Player";

        // Asignar el jugador al script CameraController
        Camera.main.GetComponent<CameraController>().player = player.transform;

        // Asignar el transform de la cámara al PlayerController
        player.GetComponent<PlayerController>().cameraTransform = Camera.main.transform;

        // Activar el PlayerInput
        player.GetComponent<PlayerInput>().enabled = true;
    }
    #endregion

    #region Server/Client time
    //Llamada por DetectPlayerCollision OnTriggerEnter.
    public void CoinCollected()
    {
        if (!IsServer) return;

        CoinsCollected.Value++;
        
    }

    void UpdateCoinUI()
    {
        if (coinText != null)
        {
            coinText.text = $"{CoinsCollected.Value}";
        }
    }
    #endregion
    #endregion

    #region Input Actions

    // Funcion llamada automaticamente cuando se recibe un movimiento vertical u horizontal (WASD-Flechas)
    public void OnMove(InputAction.CallbackContext ctx)
    {
        _input = ctx.ReadValue<Vector2>(); //Se guarda localmente
        OnMoveRpc(_input); // Sincronizar con servidor
    }
    #endregion

    #region RPC

    // El servidor recibe los nuevos valores
    [Rpc(SendTo.Server)]
    public void OnMoveRpc(Vector2 input)
    {
        _input = input;
    }
    [Rpc(SendTo.Server)]
    public void OnCameraUpdateRpc(Vector3 forward, Vector3 right)
    {
        // Calcular la direccion de movimiento en relacion a la camara
        _moveDirection = (forward * _input.y + right * _input.x).normalized;
    }

    [Rpc(SendTo.Server)]
    private void PlayEmoteRequestServerRpc(string emoteName)
    {
        netAnimator.Animator.Play(emoteName);
    }
    #endregion

    #region Delegates Methods
    //METODO SUSCRITO QUE SE LLAMA CADA VEZ QUE SE ACTUALIZA EL VALOR DEL NETWORKVATIABLE COINS SERVER
    //PARA QUE TODOS LOS CLIENTES ACTUALICEN EL TOTAL DE MONEDAS
    private void OnCoinsChanged(int oldValue, int newValue)
    {
        UpdateCoinUI(); 
    }

    #endregion
}

