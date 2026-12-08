using System.Collections;
using System.Collections.Generic;
using UnityEngine;

using Unity.Netcode;



public class GameManager : NetworkBehaviour
{
    [SerializeField]
    NetworkManager _NetworkManager;

    public NetworkVariable<int> jugadoresEnLinea = new NetworkVariable<int>();
    public NetworkVariable<int> jugadoresListos = new NetworkVariable<int>(0);
    public NetworkVariable<int> mapa1 = new NetworkVariable<int>(0);
    public NetworkVariable<int> mapa2 = new NetworkVariable<int>(0);
    public NetworkVariable<int> mapa3 = new NetworkVariable<int>(0);

    public LevelManager levelManager;
    public NetworkObject UiManager;
    public List<NetworkObject> mapas = new List<NetworkObject>();

    public GameObject lobby;

    float alturaEnPixeles = 90f;

    //LISTA DE EQUIPOS (ZOMBIES Y HUMANOS)
    public NetworkList<ulong> equipoZombies;
    public NetworkList<ulong> equipoHumanos;

    //variable para activar y desactivar la GUI (el bloque gris transparente)
    private bool mostrarGUI = true;

    // Properties Lobby
    private Vector3 spawnPoint;

    #region Monobehaviour
    void Awake()
    {
        _NetworkManager = NetworkManager.Singleton;

        foreach (var manager in FindObjectsOfType<NetworkManager>())
        {
            if (manager != NetworkManager.Singleton)
            {
                Destroy(manager.gameObject);
            }
        }

        equipoZombies = new NetworkList<ulong>();
        equipoHumanos = new NetworkList<ulong>();
    }

    void Start()
    {
        levelManager = FindObjectOfType<LevelManager>();
    }

    #endregion

    #region Server methods

    private void OnEnable()
    {
        // Suscripción al evento de arranque de Server
        _NetworkManager.OnServerStarted += OnServerStarted;

        // Suscripción al evento de cierre de Server
        _NetworkManager.OnServerStopped += OnServerStopped;

        // Syscripción al evento de jugador (Cliente) conectado
        _NetworkManager.OnClientConnectedCallback += OnClientConnected;

        _NetworkManager.OnClientConnectedCallback += PantallaCargaClientOff;

        // Suscripción al evento de jugador (Cliente) desconectado
        _NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;

        _NetworkManager.OnClientDisconnectCallback += levelManager.DisconnectPlayer;
    }

    private void OnDisable()
    {
        // Desuscripción al evento de arranque de Server
        _NetworkManager.OnServerStarted -= OnServerStarted;

        // Desuscripción al evento de cierre de Server
        _NetworkManager.OnServerStopped -= OnServerStopped;

        // Desuscripción al evento de jugador (Cliente) conectado
        _NetworkManager.OnClientConnectedCallback -= OnClientConnected;

        _NetworkManager.OnClientConnectedCallback -= PantallaCargaClientOff;

        // Desuscripción al evento de jugador (Cliente) desconectado
        _NetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;

        _NetworkManager.OnClientDisconnectCallback -= levelManager.DisconnectPlayer;
    }
    void OnServerStarted()
    {
        Debug.Log("Server listo");

        CrearLobby();
    }

    void OnServerStopped(bool j)
    {
        Debug.Log("Server cerrado");
    }

    private void PantallaCargaClientOff(ulong clientId)
    {
        var rpcParams = new ClientRpcParams
        {
            Send = new ClientRpcSendParams
            {
                TargetClientIds = new List<ulong> { clientId }
            }
        };
        PantallaCargaOffClientRpc(rpcParams);
    }
    // Este método recibe un ulong con la ID del jugador conectado
    private void OnClientConnected(ulong clientId)
    {
        if (!_NetworkManager.IsServer) return;

        jugadoresEnLinea.Value = _NetworkManager.ConnectedClients.Count;

        var rpcParams = new ClientRpcParams
        {
            Send = new ClientRpcSendParams
            {
                TargetClientIds = new List<ulong> { clientId }
            }
        };
        ActivarBotonesClientRpc(jugadoresEnLinea.Value == 1, true, rpcParams);

        if (equipoZombies == null || equipoHumanos == null)
        {
            return;
        }
        //Agregamos el cliente al equipo correspondiente
        if (equipoZombies.Count <= equipoHumanos.Count)
        {
            equipoZombies.Add(clientId);
            Debug.Log($"Jugador {clientId} es uno de los ZOMBIES");

            levelManager.SpawnLobby(clientId, spawnPoint, true);
        }
        else
        {
            equipoHumanos.Add(clientId);
            Debug.Log($"Jugador {clientId} es uno de los HUMANOS");

            levelManager.SpawnLobby(clientId, spawnPoint, false);
        }
    }

    // Este método recibe un ulon con la ID del jugador desconectado
    private void OnClientDisconnected(ulong clientId)
    {
        if (!IsServer) return;

        if (NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out var client))
        {
            NetworkObject playerObject = client.PlayerObject;
            if (playerObject != null && playerObject.IsSpawned)
            {
                playerObject.Despawn(true); // Despawn y destruir el objeto
                Debug.Log($"Se destruyó el objeto del jugador con ID: {clientId}");
            }
        }

        //Eliminamos el cliente del equipo al que pertenece
        if (equipoHumanos.Contains(clientId)) equipoHumanos.Remove(clientId);
        if(equipoZombies.Contains(clientId)) equipoZombies.Remove(clientId);

        jugadoresEnLinea.Value = _NetworkManager.ConnectedClients.Count;

    }
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
    }
    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();
    }

    public override void OnDestroy()
    {
        base.OnDestroy();
        if (equipoZombies != null)
        {
            equipoZombies.Dispose();
            equipoZombies = null;
        }
        if (equipoHumanos != null)
        {
            equipoHumanos.Dispose();
            equipoHumanos = null;
        }
    }

    void CrearLobby()
    {
        LevelBuilder levelbuilder = lobby.GetComponent<LevelBuilder>();

        levelbuilder.Build();
        spawnPoint = levelbuilder.GetSpawnPoint();

        Debug.Log("Lobby Listo");
    }

    void IniciarMundo()
    { 
        //DESACTIVAMOS LA GUI EN EL SERVER Y LE DECIMOS A LOS CLIENTES QUE LO DESACTIVEN TAMBIEN
        mostrarGUI = false;
        Debug.Log("Iniciar mundo.");

        OcultarGUIClientRpc();

        levelManager.LevelBuilder();
    }

    //Método get para obtener el equipo de un jugador específico
    public string GetEquipoJugador(ulong clientId)
    {
        if (equipoZombies.Contains(clientId)) return "Zombie";
        if (equipoHumanos.Contains(clientId)) return "Humano";
        return "Sin equipo";
    }

    public void ReiniciarMundo()
    {
        levelManager.RestoreLevel();
        Time.timeScale = 1f;

        // 1. Recoger todos los PlayerObjects (jugadores de los clientes)
        HashSet<NetworkObject> playerObjects = new HashSet<NetworkObject>();

        foreach (var kvp in NetworkManager.Singleton.ConnectedClients)
        {
            var client = kvp.Value;
            if (client.PlayerObject != null)
            {
                playerObjects.Add(client.PlayerObject);
            }
        }

        // 2. Guardar todos los NetworkObjects en una lista
        List<NetworkObject> allObjects = new List<NetworkObject>(NetworkManager.Singleton.SpawnManager.SpawnedObjectsList);

        // 3. Despawner todo excepto:
        //    - PlayerObjects
        //    - NetworkManager
        //    - Otros que quieras conservar explícitamente (como UI, LevelManager, Lobby, etc.)
        foreach (var netObj in allObjects)
        {
            if (!playerObjects.Contains(netObj) &&
                netObj != NetworkManager.Singleton &&
                netObj != UiManager &&
                netObj != levelManager.NetworkObject &&
                netObj != lobby.GetComponent<NetworkObject>() &&
                !mapas.Contains(netObj))
            {
                netObj.Despawn(true); // true: también se destruye en cliente
            }
        }

        // Volver al lobby
        LevelBuilder levelbuilder = lobby.GetComponent<LevelBuilder>();

        levelbuilder.Build();
        spawnPoint = levelbuilder.GetSpawnPoint();

        Debug.Log("Lobby Listo");

        bool primero = true;
        foreach(var clientId in equipoZombies)
        {
            if (primero)
            {
                var rpcParams = new ClientRpcParams
                {
                    Send = new ClientRpcSendParams
                    {
                        TargetClientIds = new List<ulong> { clientId }
                    }
                };
                ActivarBotonesClientRpc(primero, false, rpcParams);
                primero = false;
            }
            else{
                var rpcParams = new ClientRpcParams
                {
                    Send = new ClientRpcSendParams
                    {
                        TargetClientIds = new List<ulong> { clientId }
                    }
                };
                ActivarBotonesClientRpc(primero, false, rpcParams);
            }

            levelManager.MovePlayerToLevel(clientId, spawnPoint, true);
        }
        foreach(var clientId in equipoHumanos)
        {
            var rpcParams = new ClientRpcParams
            {
                Send = new ClientRpcSendParams
                {
                    TargetClientIds = new List<ulong> { clientId }
                }
            };
            ActivarBotonesClientRpc(primero, false, rpcParams);

            levelManager.GetComponent<LevelManager>().numberOfHumans.Value++;

            levelManager.MovePlayerToLevel(clientId, spawnPoint, true);
        }
    }
    #endregion

    #region UI
    void OnGUI()
    {
        if (!mostrarGUI) return;

        GUILayout.BeginArea(new Rect(0, 0, Screen.width, alturaEnPixeles), GUI.skin.box);
        GUILayout.BeginHorizontal(GUILayout.Height(alturaEnPixeles));
        GUIStyle estilo = new GUIStyle(GUI.skin.label);
        estilo.fontSize = 20;
        estilo.alignment = TextAnchor.MiddleCenter;


        if (!_NetworkManager.IsClient && !_NetworkManager.IsServer)
        {
            StartButtons(estilo);
        }
        else
        {
            StatusLabels();
            StatusPlayersOnline(estilo);
        }


        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }

    void StartButtons(GUIStyle estilo)
    {

        if (GUILayout.Button("Client", estilo))
        {
            levelManager.loadingPanel.SetActive(true);
            _NetworkManager.StartClient();
        }
        if(GUILayout.Button("Server", estilo)) _NetworkManager.StartServer();
    }

    void StatusLabels()
    {
        var mode = _NetworkManager.IsHost ?
            "Host" : _NetworkManager.IsServer ? "Server" : "Client";
        GUILayout.Label("Transport: " +
            _NetworkManager.NetworkConfig.NetworkTransport.GetType().Name);
        GUILayout.Label("Mode: " + mode);
    }

    void StatusPlayersOnline(GUIStyle estilo)
    {
        GUILayout.FlexibleSpace();

        //Evita que las variables valgan null cuando no hay ningún cliente en el equipo
        int zombiesOnline = equipoZombies != null ? equipoZombies.Count : 0;
        int humanosOnline = equipoHumanos != null ? equipoHumanos.Count : 0;

        GUILayout.Label($"Jugadores en linea: {jugadoresEnLinea.Value}     Equipo Zombies: {zombiesOnline}     Equipo Humanos: {humanosOnline}", estilo);

        GUILayout.FlexibleSpace();
    }


    public void StartGame()
    {
        GameObject canvas = GameObject.Find("CanvasPlayer");
        if (canvas != null)
        {
            Transform botonesTransform = canvas.transform.Find("BotonesCliente");
            if (botonesTransform != null)
            {
                botonesTransform.gameObject.SetActive(false);
            }
        }

        ActualizarListosServerRpc();
    }

    public void CerrarCanva()
    {
        GameObject canvas = GameObject.Find("CanvasPlayer");
        if (canvas != null)
        {
            Transform botonesTransform = canvas.transform.Find("PanelGameOver");
            if (botonesTransform != null)
            {
                botonesTransform.gameObject.SetActive(false);
            }

            botonesTransform = botonesTransform.Find("CanceledText");
            if (botonesTransform != null)
            {
                botonesTransform.gameObject.SetActive(false);
            }

            botonesTransform = canvas.transform.Find("BotonesCliente");
            if (botonesTransform != null)
            {
                botonesTransform.gameObject.SetActive(true);
            }
        }
    }

    public void VotarMapa1()
    {
        Mapa1ServerRPC();
    }

    public void VotarMapa2()
    {
        Mapa2ServerRPC();
    }

    public void VotarMapa3()
    {
        Mapa3ServerRPC();
    }

    #endregion

    #region RPCs

    [ServerRpc(RequireOwnership = false)]
    public void ActualizarListosServerRpc(ServerRpcParams rpcParams = default)
    {
        if (jugadoresEnLinea.Value == 1 && jugadoresListos.Value > jugadoresEnLinea.Value / 2)
            return;

        jugadoresListos.Value++;
        Debug.Log("Servidor recibe listo.");
        //QUITAR START


        if (jugadoresListos.Value > jugadoresEnLinea.Value / 2)
        {
            DesactivarStartClientRpc();
            Debug.Log("Iniciado JUEGO.");
            IniciarMundo();
            jugadoresListos.Value = 0;
        }
    }

    [ClientRpc]
    public void DesactivarStartClientRpc()
    {
        GameObject canvas = GameObject.Find("CanvasPlayer");
        if (canvas != null)
        {
            Transform botonesTransform = canvas.transform.Find("BotonesCliente");
            if (botonesTransform != null)
            {
                botonesTransform.gameObject.SetActive(false);
            }
        }
    }

    [ServerRpc(RequireOwnership = false)]
    public void Mapa1ServerRPC(ServerRpcParams rpcParams = default)
    {
        if (jugadoresEnLinea.Value == 1)
            return;

        mapa1.Value++;
        Debug.Log("Votando mapa 1.");
        //QUITAR START

        var clientRpcParams = new ClientRpcParams
        {
            Send = new ClientRpcSendParams
            {
                TargetClientIds = new List<ulong> { rpcParams.Receive.SenderClientId }
            }
        };
        DesactivarBotonesMapaClientRpc(clientRpcParams);
    }

    [ServerRpc(RequireOwnership = false)]
    public void Mapa2ServerRPC(ServerRpcParams rpcParams = default)
    {
        if (jugadoresEnLinea.Value == 1)
            return;

        mapa2.Value++;
        Debug.Log("Votando mapa 2.");
        //QUITAR START

        var clientRpcParams = new ClientRpcParams
        {
            Send = new ClientRpcSendParams
            {
                TargetClientIds = new List<ulong> { rpcParams.Receive.SenderClientId }
            }
        };
        DesactivarBotonesMapaClientRpc(clientRpcParams);
    }

    [ServerRpc(RequireOwnership = false)]
    public void Mapa3ServerRPC(ServerRpcParams rpcParams = default)
    {
        if (jugadoresEnLinea.Value == 1)
            return;

        mapa3.Value++;
        Debug.Log("Votando mapa 3.");
        //QUITAR START

        var clientRpcParams = new ClientRpcParams
        {
            Send = new ClientRpcSendParams
            {
                TargetClientIds = new List<ulong> { rpcParams.Receive.SenderClientId }
            }
        };
        DesactivarBotonesMapaClientRpc(clientRpcParams);
    }

    [ClientRpc]
    public void DesactivarBotonesMapaClientRpc(ClientRpcParams rpcParams = default)
    {
        GameObject canvas = GameObject.Find("CanvasPlayer");
        if (canvas != null)
        {
            Transform botonesTransform = canvas.transform.Find("BotonesCliente");
            if (botonesTransform != null)
            {
                botonesTransform.transform.Find("Mapas").gameObject.SetActive(false);
            }
        }
    }

    [ClientRpc]
    void OcultarGUIClientRpc()
    {
        mostrarGUI = false;
        Time.timeScale = 1f;
    }

    [ClientRpc]
    void PantallaCargaOffClientRpc(ClientRpcParams clientRpcParams = default)
    {
        levelManager.loadingPanel.SetActive(false);
        Debug.Log("Desactivando pantalla de carga");

    }
    /*
     * Recibe un booleano indicando si es el primerCliente (y debe recibir el derecho de cambiar la configuración).
     * Busca el Transform que tiene los botones del cliente y activa los necesarios.
     */
    [ClientRpc]
    void ActivarBotonesClientRpc(bool primerCliente, bool primeraVezServer, ClientRpcParams clientRpcParams = default)
    {
        mostrarGUI = true;
        //levelManager.gameOverShow = false;

        GameObject canvas = GameObject.Find("CanvasPlayer");
        if (canvas != null)
        {
            Transform botonesTransform = canvas.transform.Find("BotonesCliente");
            if (botonesTransform != null)
            {
                GameObject botones = botonesTransform.gameObject;
                if(primeraVezServer) botones.SetActive(true);

                botones.transform.Find("Mapas").gameObject.SetActive(true);
                if (primerCliente)
                {
                    for(int i = 0; i < botonesTransform.childCount; i++)
                    {
                        botonesTransform.GetChild(i).gameObject.SetActive(true);
                    }
                }
            }
            else
            {
                Debug.LogWarning("No se encontró el objeto BotonesCliente dentro de CanvasPlayer.");
            }
        }
        else
        {
            Debug.LogWarning("No se encontró el CanvasPlayer.");
        }
    }
    #endregion
}
