using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.SceneManagement;

// SERVER
public enum GameMode
{
    Tiempo,
    Monedas
}

public class LevelManager : NetworkBehaviour
{
    #region Properties

    [Header("Prefabs")]
    [SerializeField] private GameObject playerPrefab;
    [SerializeField] private GameObject zombiePrefab;

    [Header("Team Settings")]
    [Tooltip("Número de jugadores humanos")]
    [SerializeField] public NetworkVariable<int> numberOfHumans = new NetworkVariable<int>(1);

    [Tooltip("Número de zombis")]
    [SerializeField] private NetworkVariable<int> numberOfZombies = new NetworkVariable<int>(1);

    [Header("Game Mode Settings")]
    [Tooltip("Selecciona el modo de juego")]
    public NetworkVariable<GameMode> gameMode = new NetworkVariable<GameMode>();

    [Tooltip("Tiempo de partida en minutos para el modo tiempo")]
    [SerializeField] private int minutes;

    private List<Vector3> humanSpawnPoints = new List<Vector3>();
    private List<Vector3> zombieSpawnPoints = new List<Vector3>();

    // Referencias a los elementos de texto en el canvas
    private TextMeshProUGUI humansText;
    private TextMeshProUGUI zombiesText;
    private TextMeshProUGUI gameModeText;
    private TextMeshProUGUI idText;

    private NetworkVariable<int> CoinsGenerated = new NetworkVariable<int>();

    public string PlayerPrefabName => playerPrefab.name;
    public string ZombiePrefabName => zombiePrefab.name;

    private UniqueIdGenerator uniqueIdGenerator;
    private LevelBuilder levelBuilder;
    public LevelBuilder mapa1;
    public LevelBuilder mapa2;
    public LevelBuilder mapa3;

    private PlayerController playerController;

    private NetworkVariable<float> remainingSeconds = new NetworkVariable<float>();
    private NetworkVariable<bool> isGameOver = new NetworkVariable<bool>(false);

    public GameObject gameOverPanel; // Asigna el panel desde el inspector
    public GameObject loadingPanel;

    public NetworkVariable<bool> gameOverShow = new NetworkVariable<bool>(false);
    public NetworkVariable<int> panelLoadingClient = new NetworkVariable<int>(0);
    public bool panelLoadingClientShow = false;

    private GameManager gameManager;

    private NetworkVariable<bool> nivelGenerado = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public NetworkVariable<int> jugadoresReinicioPartida = new NetworkVariable<int>(0);


    #endregion

    #region Monobehaviour

    private void Awake()
    {
        // Obtener la referencia al UniqueIDGenerator
        uniqueIdGenerator = GetComponent<UniqueIdGenerator>();

        // Obtener la referencia al LevelBuilder
        //levelBuilder = GetComponent<LevelBuilder>();

        Time.timeScale = 1f; // Asegurarse de que el tiempo no esté detenido

        // Obtener la referencia del GameManager
        gameManager = FindObjectOfType<GameManager>();
    }
    private void Update()
    {
        if (!nivelGenerado.Value) return;       // Comprobacion para saber si ha empezado el nivel

        UpdateTeamUI();

        if (gameMode.Value == GameMode.Tiempo)
        {
            // Lógica para el modo de juego basado en tiempo
            HandleTimeLimitedGameMode();
        }
        else if (gameMode.Value == GameMode.Monedas)
        {
            // Lógica para el modo de juego basado en monedas
            HandleCoinBasedGameMode();
        }

        if (IsServer)
        {
            isGameOver.Value = numberOfHumans.Value <= 0 ? true : isGameOver.Value;
        }

        if (!IsServer)
        {
            if (isGameOver.Value && !gameOverShow.Value && !panelLoadingClientShow)
            {
                ShowLoadingScreen();
                ValuePanelLoadingServerRpc();
                panelLoadingClientShow = true;
            }
        }

        if (!IsServer) return;

        if (isGameOver.Value && !gameOverShow.Value && panelLoadingClient.Value >= NetworkManager.Singleton.ConnectedClients.Count)
        {
            ShowGameOverPanel();
        }

    }

    #endregion

    #region Networkbehaviour
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
    }


    #endregion

    #region Team management methods

    #region Server time
    
    public void ChangeToZombie(GameObject human, bool enabled, ulong clientIdChange)
    {
        if (!nivelGenerado.Value) return;       // Comprobacion para saber si ha empezado el nivel

        Debug.Log("Cambiando a Zombie");

        if (numberOfHumans.Value != 1)
        {
            // Guardar la posición, rotación y uniqueID del humano actual
            Vector3 playerPosition = human.transform.position;
            Quaternion playerRotation = human.transform.rotation;
            string uniqueID = human.GetComponent<PlayerController>().uniqueID;
            bool starterZombie = human.GetComponent<PlayerController>().starterZombie.Value;
            int coinsTotal = human.GetComponent<PlayerController>().CoinsCollectedTotal.Value;
            int coinsIndividual = human.GetComponent<PlayerController>().CoinsCollected.Value;

            // Destruir el humano actual
            human.GetComponent<NetworkObject>().Despawn();

            // Instanciar el prefab del zombie en la misma posición y rotación
            GameObject zombie = Instantiate(zombiePrefab, playerPosition, playerRotation);
            zombie.GetComponent<NetworkObject>().SpawnAsPlayerObject(clientIdChange);
            if (enabled) { zombie.tag = "Player"; }

            // Obtener el componente PlayerController del zombie instanciado
            PlayerController playerController = zombie.GetComponent<PlayerController>();
            if (playerController != null)
            {
                playerController.enabled = enabled;
                playerController.isZombie.Value = true; // Cambiar el estado a zombie
                playerController.starterZombie.Value = starterZombie;
                playerController.uniqueID = uniqueID; // Mantener el identificador único
                playerController.CoinsCollectedTotal.Value = coinsTotal;
                playerController.CoinsCollected.Value = coinsIndividual;

                numberOfHumans.Value--; // Reducir el número de humanos
                numberOfZombies.Value++; // Aumentar el número de zombis
                UpdateTeamUI();
            }
            else
            {
                Debug.LogError("PlayerController no encontrado en el zombie instanciado.");
            }
        }
        else
        {
            numberOfHumans.Value--; // Reducir el número de humanos
            numberOfZombies.Value++; // Aumentar el número de zombis
            UpdateTeamUI();
        }
    }

    private void ChangeToHuman(ulong clientId, NetworkObject playerObject)
    {
        Debug.Log("Cambiando a Humano");

        // Obtener la referencia al jugador
        if (playerObject != null)
        {
            // Guardar la posición, rotación y uniqueID del humano actual
            Vector3 playerPosition = playerObject.transform.position;
            Quaternion playerRotation = playerObject.transform.rotation;
            string uniqueID = playerController.uniqueID;
            bool starterZombie = playerController.starterZombie.Value;

            // Destruir el zombie actual
            playerObject.GetComponent<NetworkObject>().Despawn();

            // Instanciar el prefab del zombie en la misma posición y rotación
            GameObject human = Instantiate(playerPrefab, playerPosition, playerRotation);
            human.GetComponent<NetworkObject>().SpawnAsPlayerObject(clientId);
            if (enabled) { human.tag = "Player"; }

            // Obtener el componente PlayerController del zombie instanciado
            PlayerController playerControllerHuman = human.GetComponent<PlayerController>();
            if (playerControllerHuman != null)
            {
                playerControllerHuman.enabled = enabled;
                playerControllerHuman.isZombie.Value = false; // Cambiar el estado a zombie
                playerControllerHuman.starterZombie.Value = starterZombie;
                playerControllerHuman.uniqueID = uniqueID; // Mantener el identificador único
            }
        }
        else
        {
            Debug.LogError("No se encontró el jugador actual.");
        }
    }

    // Spawn al nivel, en verdad es moverlo
    public void MovePlayerToLevel(ulong clientId, Vector3 spawnPosition, bool lobby)
    {
        string id = null;
        Debug.Log($"Instanciando jugador en {spawnPosition}");

        if (NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out var networkClient))
        {
            var playerObject = networkClient.PlayerObject;

            playerObject.transform.position = spawnPosition;

            PlayerController playerController = playerObject.GetComponent<PlayerController>();
            id = playerController.uniqueID;
            // Comprobar si era un humano
            if (!playerController.starterZombie.Value && playerController.isZombie.Value)
            {
                ChangeToHuman(clientId, playerObject);
            }

            if (!playerController.starterZombie.Value && !lobby)
            {
                playerController.CoinsCollected.Value = 0;
            }
            

            //Evita errores de referencia para el modo de monedas
            if (!playerController.isZombie.Value)
            {
                this.playerController = playerController;
            }
        }

        if (lobby) return;
        var rpcParams = new ClientRpcParams
        {
            Send = new ClientRpcSendParams
            {
                TargetClientIds = new List<ulong> { clientId }
            }
        };
        ActivateCanvasClientRpc(id, rpcParams);

    }

    private void SpawnTeams()
    {
        Debug.Log("Instanciando equipos");
        if (humanSpawnPoints.Count <= 0) { return; }

        // Asignación de los equipos en el server
        for (int i = 0; i < numberOfHumans.Value; i++)
        {
            if (i < humanSpawnPoints.Count) {
                MovePlayerToLevel(gameManager.equipoHumanos[i], humanSpawnPoints[i], false);
            }
        }

        for (int i = 0; i < numberOfZombies.Value; i++)
        {
            if (i < zombieSpawnPoints.Count)
            {
                MovePlayerToLevel(gameManager.equipoZombies[i], zombieSpawnPoints[i], false);
            }
        }

    }

    // Este spawn se el general, para el spawn real
    public void SpawnLobby(ulong clientId, Vector3 spawnPosition, bool isZombie)
    {
        Debug.Log($"Instanciando jugador en {spawnPosition}");
        GameObject prefab = null;
        if (isZombie)
        {
            prefab = zombiePrefab;
        }
        else
        {
            prefab = playerPrefab;
        }
        if (prefab != null)
        {
            Debug.Log($"Instanciando jugador en {spawnPosition}");
            // Crear una instancia del prefab en el punto especificado
            GameObject player = Instantiate(prefab, spawnPosition, Quaternion.identity);
            PlayerController playerController = player.GetComponent<PlayerController>();

            //Evita errores de referencia para el modo de monedas
            if (!isZombie)
            {
                this.playerController = playerController;
            }

            NetworkObject netObj = player.GetComponent<NetworkObject>();

            if (netObj != null)
            {
                netObj.SpawnAsPlayerObject(clientId);           // Esto es spawnear un jugador 

                playerController.isZombie.Value = isZombie;
                playerController.starterZombie.Value = isZombie;
                playerController.uniqueID = uniqueIdGenerator.GenerateUniqueID();
                player.tag = "Player";
            }
            else
            {
                Debug.LogError("El NetworkObject no ha sido encontrado");
            }
        }
        else
        {
            Debug.LogError("Faltan referencias al prefab o al punto de aparición.");
        }
    }
    #endregion

    #region Server / Client time
    private void UpdateTeamUI()
    {
        if (humansText != null)
        {
            humansText.text = $"{numberOfHumans.Value}";
        }

        if (zombiesText != null)
        {
            zombiesText.text = $"{numberOfZombies.Value}";
        }
    }
    #endregion

    #region Client time
    void ShowLoadingScreen()
    {
        Debug.Log("RPC LOADING SCREEN ACTIVE");
        loadingPanel.SetActive(true);
    }
    #endregion

    #endregion

    #region RPCs

    [ServerRpc(RequireOwnership = false)]
    private void SetGameModeServerRpc(int index)
    {
        switch (index)
        {
            case 0:
                gameMode.Value = GameMode.Monedas;
                break;
            case 1:
                gameMode.Value = GameMode.Tiempo;
                break;
            default:
                Debug.LogWarning("Índice de modo de juego no reconocido");
                break;
        }
    }



    [ServerRpc(RequireOwnership = false)]
    void ValuePanelLoadingServerRpc(){
        panelLoadingClient.Value++;
    }

    [ClientRpc]
    void HideLoadingScreenClientRpc() 
    {
        Debug.Log("RPC LOADING SCREEN HIDE");
        loadingPanel.SetActive(false);
        //panelLoadingClientShow = false;
    }

    [ClientRpc]
    void ShowGameOverPanelClientRpc(bool canceledGame,bool victory, bool isZombie, bool starterZombie,ClientRpcParams clientRpcParams = default) 
    {
        Debug.Log("RPC GAME OVER RECIBIDA");
        gameOverPanel.SetActive(true);

        if (canceledGame) {
            GameObject canvas = GameObject.Find("CanvasPlayer");
            canvas.transform.Find("BotonesCliente").gameObject.SetActive(false);

            gameOverPanel.transform.Find("MenuPrincipalButton").gameObject.SetActive(true);
            if (isZombie) 
            {
                gameOverPanel.transform.Find("CanceledText").gameObject.SetActive(true);
                Debug.Log("Partida cancelada por abandono de equipo humanos");
            }
            else
            {
                gameOverPanel.transform.Find("CanceledText").gameObject.SetActive(true);
                Debug.Log("Partida cancelada por abandono de equipo zombie");
            }

            gameOverPanel.transform.Find("VictoryText").gameObject.SetActive(false);
            gameOverPanel.transform.Find("ParcialVictory").gameObject.SetActive(false);
            gameOverPanel.transform.Find("GameOverText").gameObject.SetActive(false);
        }
        else
        {
            if (victory && isZombie)
            {
                if (starterZombie)
                {
                    Debug.Log("Ganaste zombie");
                    gameOverPanel.transform.Find("VictoryText").gameObject.SetActive(true);
                }
                else
                {
                    Debug.Log("Ganaste a mitad");
                    gameOverPanel.transform.Find("ParcialVictory").gameObject.SetActive(true);
                }

            }
            else if (victory && !isZombie)
            {
                Debug.Log("Ganaste humano");

                gameOverPanel.transform.Find("VictoryText").gameObject.SetActive(true);
            }
            else if (!victory && isZombie)
            {
                Debug.Log("Perdiste zombie");
                gameOverPanel.transform.Find("GameOverText").gameObject.SetActive(true);
            }
            else
            {
                Debug.Log("Perdiste humano");
                gameOverPanel.transform.Find("GameOverText").gameObject.SetActive(true);
            }
        }
        

        Cursor.lockState = CursorLockMode.None; // Desbloquea el cursor
        Cursor.visible = true; // Hace visible el cursor
    }
    
    [ClientRpc]
    void ActivateCanvasClientRpc(string id, ClientRpcParams clientRpcParams = default)
    {
        playerController = GameObject.FindGameObjectWithTag("Player").GetComponent<PlayerController>();
        // Buscar el objeto "CanvasPlayer" en la escena
        GameObject canvas = GameObject.Find("CanvasPlayer");

        Transform panel = canvas.transform.Find("BotonesCliente");
        panel.gameObject.SetActive(false);

        panel = canvas.transform.Find("PanelHud");
        panel.gameObject.SetActive(true);

        if(gameMode.Value == GameMode.Tiempo) {
            panel.Find("GameModeCoin").gameObject.SetActive(false);
            panel.Find("GameModeTime").gameObject.SetActive(true);
        } else {
            panel.Find("GameModeCoin").gameObject.SetActive(true);
            panel.Find("GameModeTime").gameObject.SetActive(false);
        }

        humansText = panel.Find("HumansValue").GetComponent<TextMeshProUGUI>();
        zombiesText = panel.Find("ZombiesValue").GetComponent<TextMeshProUGUI>();
        gameModeText = panel.Find("GameModeConditionValue").GetComponent<TextMeshProUGUI>();
        idText = panel.Find("IDValue").GetComponent<TextMeshProUGUI>();

        idText.text = $"{id}";
        panelLoadingClientShow = false;
    }
    #endregion

    #region Modo de juego

    private void HandleTimeLimitedGameMode()
    {
        // Implementar la lógica para el modo de juego basado en tiempo
        if (isGameOver.Value) return;

        //EL SERVIDOR SE ENCARGA DE MODIFICAR EL TIEMPO Y TODO EL MUNDO ACTUALIZA SU TEXTO CON
        //LA VARIABLE BUENA

        if (IsServer)
        {
            // Decrementar remainingSeconds basado en Time.deltaTime
            remainingSeconds.Value -= Time.deltaTime;

            // Comprobar si el tiempo ha llegado a cero
            if (remainingSeconds.Value <= 0)
            {
                isGameOver.Value = true;
                remainingSeconds.Value = 0;
            }
        } 

        // Convertir remainingSeconds a minutos y segundos
        int minutesRemaining = Mathf.FloorToInt(remainingSeconds.Value / 60);
        int secondsRemaining = Mathf.FloorToInt(remainingSeconds.Value % 60);

        // Actualizar el texto de la interfaz de usuario
        if (gameModeText != null)
        {
            gameModeText.text = $"{minutesRemaining:D2}:{secondsRemaining:D2}";
        }

    }

    private void HandleCoinBasedGameMode()
    {
        if (isGameOver.Value) return;

        // Implementar la lógica para el modo de juego basado en monedas
        if (gameModeText != null)
        {
            if(playerController == null) playerController = GameObject.FindGameObjectWithTag("Player").GetComponent<PlayerController>();

            gameModeText.text = $"{playerController.CoinsCollectedTotal.Value}/{CoinsGenerated.Value}";

            if (playerController.CoinsCollectedTotal.Value == CoinsGenerated.Value && IsServer)
            {
                isGameOver.Value = true;
            }
        }
    }

    private void ShowGameOverPanel()
    {
        if (!IsServer) return;

        gameOverShow.Value = true;

        if (gameOverPanel != null)
        {
            Time.timeScale = 0f;
            gameOverPanel.SetActive(true); // Muestra el panel de Game Over

            if (gameMode.Value == GameMode.Monedas) //SI JUGAMOS A MONEDAS
            {
                Debug.Log("MODO MONEDAS GAME OVER");

                //AÑADIMOS A TODOS LOS JUGADORES PARA MANDARLE UN RPC CON LAS INTRUCCIONES DEL FINAL DE JUEGO
                //DEPENDIENDO SI ES HUMANO, HA GANADO, HA PERDIDO, ...
                GameObject[] todosJugadores = GameObject.FindGameObjectsWithTag("Player");

                if (todosJugadores != null)
                {
                    foreach(GameObject player in todosJugadores)
                    {
                        PlayerController controller = player.GetComponent<PlayerController>();

                        if (controller != null)
                        {
                            var clientRpcParams = new ClientRpcParams
                            {
                                Send = new ClientRpcSendParams
                                {
                                    TargetClientIds = new[] { controller.OwnerClientId }
                                }
                            };
                            bool victory = controller.isZombie.Value ? (numberOfHumans.Value == 0) : (numberOfHumans.Value != 0);
                            ShowGameOverPanelClientRpc(false, victory, controller.isZombie.Value, controller.starterZombie.Value, clientRpcParams);
                        }
                    }
                }

                Cursor.lockState = CursorLockMode.None; // Desbloquea el cursor
                Cursor.visible = true; // Hace visible el cursor
            } 
            else //SI JUGAMOS A TIEMPO
            {
                Debug.Log("MODO TIEMPO GAME OVER");

                //AÑADIMOS A TODOS LOS JUGADORES PARA MANDARLE UN RPC CON LAS INTRUCCIONES DEL FINAL DE JUEGO
                //DEPENDIENDO SI ES HUMANO, HA GANADO, HA PERDIDO, ...
                GameObject[] todosJugadores = GameObject.FindGameObjectsWithTag("Player");

                if (todosJugadores != null)
                {
                    foreach (GameObject player in todosJugadores)
                    {
                        PlayerController controller = player.GetComponent<PlayerController>();

                        if (controller != null)
                        {
                            var clientRpcParams = new ClientRpcParams
                            {
                                Send = new ClientRpcSendParams
                                {
                                    TargetClientIds = new[] { controller.OwnerClientId }
                                }
                            };
                            bool victory = controller.isZombie.Value ? (numberOfHumans.Value == 0) : (numberOfHumans.Value != 0);
                                ShowGameOverPanelClientRpc(false, victory, controller.isZombie.Value, controller.starterZombie.Value, clientRpcParams);

                        }
                    }
                }
                else
                {
                    Debug.Log("No se encontro al jugador");
                }

                // Gestión del cursor
                Cursor.lockState = CursorLockMode.None; // Desbloquea el cursor
                Cursor.visible = true; // Hace visible el cursor

            }
        }
        gameManager.ReiniciarMundo();

        HideLoadingScreenClientRpc();
    }

    //VOLVER AL MENU + CERRAR LA CONEXION
    public void ReturnToMainMenu()
    {
        NetworkManager.Singleton.Shutdown();
        SceneManager.LoadScene("MenuScene");
    }


    #endregion

    #region Team Settings Level
    public void OnGameModeChanged(int index)
    {
        SetGameModeServerRpc(index);
    }

    public void LevelBuilder()
    {
        if (!IsServer) return;

        if(gameManager.mapa1.Value < gameManager.mapa2.Value && gameManager.mapa2.Value > gameManager.mapa3.Value)
        {
            levelBuilder = mapa2;
        }
        else if(gameManager.mapa1.Value > gameManager.mapa2.Value && gameManager.mapa1.Value > gameManager.mapa3.Value)
        {
            levelBuilder = mapa1;
        }
        else
        {
            levelBuilder = mapa3;
        }

            gameManager.mapa1.Value = 0;
        gameManager.mapa2.Value = 0;
        gameManager.mapa3.Value = 0;
        
        Debug.Log("Despertando el nivel");

        numberOfHumans.Value = gameManager.equipoHumanos.Count;
        numberOfZombies.Value = gameManager.equipoZombies.Count;

        remainingSeconds.Value = minutes * 60;

        GameObject canvas = GameObject.Find("CanvasPlayer");

        Transform panel = canvas.transform.Find("BotonesCliente");
        panel.gameObject.SetActive(false);

        panel = canvas.transform.Find("PanelHud");

        humansText = panel.Find("HumansValue").GetComponent<TextMeshProUGUI>();
        zombiesText = panel.Find("ZombiesValue").GetComponent<TextMeshProUGUI>();
        gameModeText = panel.Find("GameModeConditionValue").GetComponent<TextMeshProUGUI>();
        idText = panel.Find("IDValue").GetComponent<TextMeshProUGUI>();

        // Obtener los puntos de aparición y el número de monedas generadas desde LevelBuilder
        if (levelBuilder != null)
        {
            levelBuilder.Build();
            humanSpawnPoints = levelBuilder.GetHumanSpawnPoints();
            zombieSpawnPoints = levelBuilder.GetZombieSpawnPoints();
            CoinsGenerated.Value = levelBuilder.GetCoinsGenerated();
        }

        SpawnTeams();

        UpdateTeamUI();

        nivelGenerado.Value = true;
    }

    public void RestoreLevel()
    {
        gameOverShow.Value = false;
        isGameOver.Value = false;
        nivelGenerado.Value = false;

        panelLoadingClient.Value = 0;

        List<PlayerController> players = FindObjectsOfType<PlayerController>().ToList();
        foreach (var player in players)
        {
            player.CoinsCollectedTotal.Value = 0;
        }
    }

    #endregion

    #region Delegate Methods
    public void DisconnectPlayer(ulong clientId)
    {
        if (!IsServer) return;

        if (gameOverShow.Value) return;

        numberOfHumans.Value = gameManager.equipoHumanos.Count;
        numberOfZombies.Value = gameManager.equipoZombies.Count;

        if(numberOfHumans.Value == 0 || numberOfZombies.Value == 0)
        {
            Time.timeScale = 0f;
            gameOverPanel.SetActive(true); // Muestra el panel de Game Over
            gameOverShow.Value = true;

            Cursor.lockState = CursorLockMode.None; // Desbloquea el cursor
            Cursor.visible = true; // Hace visible el cursor
        }

        if (numberOfHumans.Value == 0)
        {
            List<ulong> clientIds = new List<ulong>();
            foreach (ulong id in gameManager.equipoZombies)
            {
                if (NetworkManager.Singleton.ConnectedClients.ContainsKey(id))
                {
                    clientIds.Add(id);
                }
            }

            var clientRpcParams = new ClientRpcParams
            {
                Send = new ClientRpcSendParams
                {
                    TargetClientIds = clientIds
                }
            };
            ShowGameOverPanelClientRpc(true, true, true, true, clientRpcParams);
        }
        else if (numberOfZombies.Value == 0)
        {
            List<ulong> clientIds = new List<ulong>();
            foreach (ulong id in gameManager.equipoHumanos)
            {
                if (NetworkManager.Singleton.ConnectedClients.ContainsKey(id))
                {
                    clientIds.Add(id);
                }
            }

            var clientRpcParams = new ClientRpcParams
            {
                Send = new ClientRpcSendParams
                {
                    TargetClientIds = clientIds
                }
            };
            ShowGameOverPanelClientRpc(true, true, false, false, clientRpcParams);
        }
    }

    #endregion
}




