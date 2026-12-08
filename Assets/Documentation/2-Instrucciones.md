# Cosas a realizar **Offline** -> =)
1. Fase de configuración
   - Se debe poder elegir desde el menú el modo de juego indicando también el tiempo disponible o la densidad de generación de monedas. =)
   - Se debe poder cambiar el tamaño del mapa o configurarlo a gusto. =)

2. Fase de creación de equipos
   - Se debe equiparar los equipos de forma que se formen equipos con el mismo número de jugadores y en caso de que el número de jugadores sea impar, se establecerá siempre con un miembro más el equipo de zombis, también mediante un reparto aleatorio. -> **Esto para el online**

3. Fin de partida
   - Si todos los humanos son convertidos a zombis la vista de game over muestra un mensaje de victoria para los zombis. De forma estricta, los zombis iniciales deberían ver un mensaje de victoria total y los zombis convertidos un mensaje de victoria parcial y el último en sobrevivir un mensaje de derrota. -> **Esto para el online**
   - En el modo tiempo, si al menos aguanta un humano cuando se agota el  tiempo definido, los humanos que hayan aguantado deberían ver el mensaje de victoria total y los zombis un mensaje de derrota. =)
   - En el modo monedas, si los humanos recogen todas las monedas deberán ver el mensaje de victoria total y los zombis el de derrota. =)

# Cosas a realizar **Online**
1. Fase de conexión
   - Los jugadores se conectan al servidor

2. Fase de creación de equipos
   - La asignacion de equipos: asignar los jugadores al conectarse a los personajes de los equipos humano o zombi.

3. Fase de juego
   - Un jugador humano recoge monedas cuando colisiona con ellas y el contador de monedas recogidas se incrementa consecuentemente. 
   - Un jugador zombi no interacciona de ningún modo con las monedas. 
   - Un jugador zombi entra en contacto con un jugador humano: el jugador humano se convierte en zombi y pasa a ser de este equipo, incluyendo su condición de victoria. 
   - La sincronización de los estados del juego: garantizar que las posiciones y estados de los jugadores se sincronicen entre todos los clientes.

4. Fin de partida
   - Que se sincronicen todos los modos de gameover a cada humano y zombie con las diferentes restricciones.
   - Si un bando abandona la partida, se muestra un mensaje indicando que la partida ha sido cancelada por abandono.
   

# Ideas
Para realizar la conexion como inicio hay que ajustar el canvas para que se sincronice con el GameManager y a partir de ahi lo que tenemos que hacer es la gestion de equipos y despues de todo esto lo que hay que hacer hacer un listo y no listo de jugadores y cuando todos den a listo iniciar la partida asignando uno por uno a los jugadores.