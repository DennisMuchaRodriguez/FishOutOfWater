# Guía del proyecto — Fish Out Of Water

Referencia completa de **cómo está armado el juego** y de **todos los valores del Inspector**.
Los valores "En escena" son los que tiene ahora `SampleScene` (los que no aparecen son iguales al valor por defecto).

**Índice**
1. [La cámara: qué pasaba y cómo funciona ahora](#1-la-cámara)
2. [Estructura de la escena](#2-estructura-de-la-escena)
3. [Cómo se genera todo al darle Play](#3-cómo-se-genera-todo-al-darle-play)
4. [Flujo de la partida (oleadas, victoria y derrota)](#4-flujo-de-la-partida)
   - [Menú, mapa de niveles, cómics y progreso](#menú-mapa-de-niveles-cómics-y-progreso)
   - [Modo Supervivencia (oleadas sin fin)](#modo-supervivencia-oleadas-sin-fin)
   - [Modo Cooperativo en línea (salas de 4 con código)](#modo-cooperativo-en-línea-salas-de-4-con-código)
5. [Inspector: GameDirector y archivos de datos (Niveles, Aves, Peces, Cómics)](#5-inspector-gamedirector)
6. [Inspector: agua (LakeVolume, LakeWater y material del agua)](#6-inspector-agua)
7. [Inspector: PlayerController_Base (el pez protagonista)](#7-inspector-playercontroller_base)
8. [Inspector: PlayerShooting y SuitFX](#8-inspector-playershooting-y-suitfx)
9. [Inspector: interfaz (UI_PlayerStatus, HelmetVisorHUD, PauseMenu, GameHUD, MainMenu)](#9-inspector-interfaz)
10. [Componentes que se crean por código (peces, pájaros, munición...)](#10-componentes-creados-por-código)
11. [Cosas a revisar en la escena](#11-cosas-a-revisar-en-la-escena)
12. [Celular (Android): controles táctiles, ajustes y cómo armar el APK](#12-celular-android)

---

## 1. La cámara

### Qué pasaba
Las versiones anteriores de la cinemática **cambiaban de cámara**: apagaban la cámara del jugador y encendían otra (o movían la del jugador desde otro script). Si la cinemática no terminaba bien, la cámara activa seguía siendo la de la cinemática apuntando a los pájaros.

### Cómo funciona ahora
- Hay **una sola cámara**: `PlayerCamera`. Nunca se apaga ni se reemplaza.
- `PlayerController_Base.LateUpdate()` coloca esa cámara **todos los frames**:
  1. Calcula la vista normal: posición del jugador + `First Person Offset` (o `Third Person Offset`), más el balanceo al caminar, el vaivén al nadar, la vibración del propulsor, la sacudida por daño, el retroceso del disparo y el FOV dinámico.
  2. Le pregunta a la cinemática si hay un plano activo (`WaveCinematic.TryGetPose`). Si lo hay, **mezcla** la vista normal con el plano según un peso de 0 a 1:
     - 0 → vista normal
     - 1 → plano de la cinemática
- La cinemática (`WaveCinematic`) **no toca ninguna cámara**: solo calcula el plano estilo Star Fox (por encima del hombro, siguiendo a la bandada que llega del cielo) y el peso:
  - Entra en 0.9 s.
  - Dura `Cinematic Duration` segundos. Se salta con **Espacio, Enter o clic** después de 0.6 s.
  - Vuelve a tu vista en 0.7 s.
- **No se puede quedar trabada**:
  - Si la cinemática termina, se salta, se destruye, falla o deja de actualizarse medio segundo, el peso vale 0 y en el siguiente frame la cámara ya muestra la vista normal.
  - Usa tiempo real: no le afecta `Time.timeScale`. En pausa se detiene.
  - Tiene un tope de seguridad de duración + 15 s.
- Mientras dura: el jugador queda congelado (no se mueve ni dispara), el casco y el HUD se ocultan y aparecen las barras de cine. Los controles vuelven cuando la cámara termina de regresar.

### El filtro bajo el agua
- El efecto submarino (el `Underwater Volume` y el tinte del casco) se decide **cada frame según dónde está la cámara**, no según la altura de los ojos del jugador. Por eso también funciona en tercera persona y durante la cinemática.
- Al meter la cámara en el agua el filtro entra de golpe; al sacarla se quita en un instante corto (`Underwater Transition Speed`).
- La cámara nunca queda partida por la superficie: si quedaría justo en la línea del agua, se coloca unos centímetros arriba o abajo. Antes, con media pantalla bajo el agua y el filtro apagado, se veía el fondo gris.

### Qué no hacer
- **No pongas otra cámara activa** en la escena (ni otra "Main Camera"). La que agregaste ("Main Camera ") quedó **desactivada**, porque renderizaba todo dos veces y duplicaba el AudioListener. Puedes borrarla.
- `PlayerCamera` debe estar asignada en `PlayerController_Base > Camera Holder`. Al darle Play se separa del jugador (queda en la raíz de la jerarquía): es normal.

---

## 2. Estructura de la escena

El juego tiene dos escenas (en Build Settings, en este orden):
- **MainMenu**: menú principal, elección de modo y mapa de niveles. Tiene una cámara y un objeto con `MainMenu`, que construye toda la interfaz por código.
- **SampleScene**: el lago donde se juega cada nivel (objetos en la tabla de abajo).

Datos del juego (fuera de las escenas):
- `Assets/Data/Niveles`: los 20 niveles (Nivel_01 a Nivel_20).
- `Assets/Data/Aves`: las 9 aves (Gaviota, Martín pescador, Charrán, Garza, Cormorán, Serreta, Pelícano, Águila pescadora y el Piquero kamikaze) y los 4 jefes (Garza Gris, Pelícano Saco, Cormorán Rey, Reina Águila).
- `Assets/Data/Mejoras` y `Assets/Resources/TallerPlan`: las mejoras del traje y qué ofrece el Taller en cada visita.
- `Assets/Resources/Decoracion/Decoracion_Lago`: qué decoración se reparte alrededor y dentro del lago (bosque, orilla, plantas acuáticas, algas, piedras, chatarra). Ver [Vegetación y ambiente del lago](#vegetación-y-ambiente-del-lago).
- `Assets/Resources/Ambiente/Cielo_Lago` y `Assets/Ambiente/CieloEstilizado.shader`: el cielo del lago.
- `Assets/Resources/Sonidos`: los sonidos (ver [Sonido](#sonido-assetsscritpsaudio)).
- `Assets/Data/Peces`: Pez_Naranja, Pez_Dorado y Pez_Rosa.
- `Assets/Data/Comics`: los cómics de la historia; sus dibujos están en `Assets/Art/Comics` (ver [Cómics de la Historia](#cómics-de-la-historia-bocetos-herramientascomics)).
- `Assets/Resources/LevelCatalog`: la lista ordenada de niveles que lee el mapa.
- `Assets/Resources/Fonts`: fuentes de la interfaz (Oxanium, Rajdhani y Lilita One, licencia OFL).

| Objeto (SampleScene) | Componentes propios | Para qué |
|---|---|---|
| **PlayerBase** (tag Player, capa Player) | Rigidbody, `PlayerController_Base`, `PlayerShooting`, `SuitFX` | El pez protagonista: movimiento, cámara, disparo y efectos del traje |
| **PlayerCamera** (tag MainCamera) | Camera, AudioListener | La única cámara del juego (la mueve `PlayerController_Base`) |
| **GameDirector** | `GameDirector`, `LakeVolume` | Cerebro de la partida: genera peces, pájaros y munición, controla las oleadas, la cinemática y la victoria o derrota |
| **Lago_Agua** (tag Water, capa Water) | MeshFilter, MeshRenderer, `LakeWater` | El agua: se genera sola rellenando el hueco del terreno |
| **UiManager** | `UI_PlayerStatus`, `PauseMenu` | Barras de energía, munición y armadura; pausa, muerte y fin de partida |
| **VistaInterior** | `HelmetVisorHUD` | Vista desde dentro del casco (marco, cristal, retícula) |
| **Global Volume** / **Global Volume (1)** | Volume (URP) | Postproceso general / efecto bajo el agua (`Underwater Volume` del jugador) |
| Terrain_* | Terrain | Terreno (capa Default): 9 terrenos de 600 m. Los pinta `TerrainStylizer` (pasto, tierra, arena, lecho y roca); en las builds va pintado de fábrica (ver la sección 11, punto 8) |
| Water, Sphere (1) (desactivados) | Scripts de Bitgem | Agua vieja del asset. No se usa |
| "Main Camera " (desactivada) | Camera | Duplicada. Bórrala |

**Se crea por código al darle Play** (no lo busques en la jerarquía antes de jugar):
- **Peces**: `Pez_<tipo>_<n>`, con Rigidbody, SphereCollider, `FishAI`, `WaterInteractor` y un hijo `Visual` con tu modelo.
- **Pájaros**: `Ave_<tipo>_<oleada>_<n>`, con Rigidbody, SphereCollider, `Damageable`, `BirdAI`, `WaterInteractor` y un hijo `Visual`.
- **Cápsulas de munición**: `CapsulaMunicion`, con `AmmoPickup`.
- **`GameHUD`** (objetivos, mensajes, flechas y barras de cine): se agrega al objeto GameDirector.
- **`CinematicaOleada`**: un objeto vacío con `WaveCinematic` mientras dura la cinemática.
- Partículas de salpicaduras, burbujas y propulsor: las crean `LakeWater` y `SuitFX`.

**Capas y tags que usa el código** (Project Settings > Tags and Layers):
- Capas: `Player` (3), `Water` (4), `Fish` (6).
- Tags: `Player`, `Enemy` (pájaros), `Fish` (peces), `Water`.

---

## 3. Cómo se genera todo al darle Play

En orden:

1. **`LakeWater.Start`**: construye la malla del agua.
   - Muestrea la altura del terreno en una cuadrícula de celdas de `Cell Size` alrededor del objeto (hasta `Max Extent` metros).
   - Rellena "como balde de pintura" todas las celdas cuyo suelo está por debajo del nivel del agua. El nivel del agua es la **Y del objeto Lago_Agua**.
   - Mete la malla `Shore Overlap` celdas bajo la orilla para que no queden huecos.
   - En el editor (sin Play) se reconstruye sola al mover el objeto o cambiar ajustes.
2. **`GameDirector.Start`**:
   1. Busca al jugador y al `LakeVolume` si no están asignados, y hace `lake.Recalculate()`, que lee la forma del agua.
   2. Si no hay agua válida, muestra un error en la consola y **se apaga** (no habrá peces ni oleadas). Revisa la consola si "no pasa nada".
   3. **Elige el nivel** (`ResolveLevel`): el que elegiste en el mapa del menú. Si diste Play directo en SampleScene, usa `Test Level` (y si está vacío, el primero del catálogo).
   4. **Arma el plan de la partida** (`BuildPlan`) con los datos del nivel: peces, cardúmenes, % de pérdida y oleadas. Si el nivel no tiene peces u oleadas con aves, muestra un error y no empieza.
   5. Agrega `GameHUD`.
   6. **Genera los peces** (`SpawnFish`):
      - Crea `Schools` puntos de cardumen dentro del agua.
      - Por cada tipo de pez del plan, crea su cantidad de peces, repartidos entre los cardúmenes, a 0.5–1.6 m bajo la superficie.
      - A cada pez le pone el modelo con `CreateVisual` y le aplica su tipo (velocidad, aguante, animación).
   7. **Genera las cápsulas de munición** (`Ammo Pickups` veces):
      - Con probabilidad `Underwater Pickup Chance` aparece bajo el agua (1.2–3 m); si no, flota en la superficie.
   8. Arranca el **flujo de la partida** (`GameFlow`).

**`CreateVisual` (cómo se pone tu modelo):**
1. Crea un hijo vacío llamado `Visual`, con la **rotación**, **posición** (`Model Offset`) y **escala** del tipo.
2. Instancia tu modelo dentro de `Visual`, sin rotación ni escala propias.
3. Le quita los colliders (el collider es la esfera del pez o pájaro).
4. Si pusiste `Material Override`, lo aplica a todos los renderers.
5. Pone todo en la capa del actor.
6. Si pusiste `Animator Controller`, lo asigna al Animator del modelo (o le agrega uno) y desactiva el root motion.

Si un pez o un ave **no tiene modelo**, se usa una cápsula de prueba.

---

## 4. Flujo de la partida

`GameFlow` repite esto por cada oleada del plan (las **Waves** del Nivel que se está jugando):

1. **Calma**: cuenta atrás de `Delay Before` segundos (en el HUD aparece "NIVEL n · NOMBRE"). Los peces nadan en cardumen y los cardúmenes se mueven cada 8–14 s.
2. **Aparecen los pájaros** (`SpawnWave`):
   - Elige una dirección: `Arrival Yaw` en grados, o aleatoria si vale -1.
   - Coloca los pájaros de la oleada en **formación en V** a `Arrival Distance` metros del centro del lago y `Arrival Height` metros de altura.
   - Salen exactamente las aves de su lista **Birds** (tipo y cantidad).
   - La vida de cada pájaro es `Health × Health Multiplier` de la oleada.
   - Los pájaros vuelan hacia el lago a 14–20 m de altura. Mientras llegan, no cazan.
3. **Cinemática** (si `Play Arrival Cinematic` está activo y, con `Cinematic Only First Wave`, solo en la primera oleada). El juego espera a que termine.
4. **Oleada activa**: espera hasta que **todos los pájaros de la partida estén muertos**. Entonces muestra "OLEADA SUPERADA" y pasa a la siguiente.
5. Al terminar la última oleada: **victoria** ("¡LAGO A SALVO!") con **1 a 3 estrellas** según los peces salvados (`Two Stars` / `Three Stars` del Nivel). En modo Historia se guardan las estrellas y se desbloquea el nivel siguiente.

**Derrota**: si cazan `TotalFish × Max Fish Loss Fraction` peces (redondeado hacia arriba; la fracción es la del Nivel) o si el jugador muere (armadura en 0).

**Al terminar**: cámara lenta 2 s, el cómic de después (si lo hay y es la primera vez que lo ganas) y la pantalla de resultado (`PauseMenu`).

**Eventos que escucha el HUD**:
- `Banner`: título grande.
- `Toast`: mensajes cortos ("UN PEZ FUE CAZADO", "+10 MUNICIÓN", "DEPREDADOR ABATIDO"...).
- `Letterbox`: barras de cine.

**Peces** (árbol de comportamiento de `FishAI`, por prioridad):
1. Atrapado o muerto → espera (lo lleva el pájaro).
2. Cayendo o en tierra → aletea hacia el agua; si pasa `Suffocate Time` s fuera, muere.
3. Amenaza cerca (un pájaro bajo a menos de `Threat Radius`, o uno que lo caza a 1.5×) → **huye solo por el agua**:
   - Con energía, hacia lo profundo (`Panic Depth`) en zigzag.
   - Agotado, en horizontal cerca de la superficie.
4. Agotado y hondo → sube a respirar.
5. Si no pasa nada de lo anterior → nada en cardumen.

Cuando atrapan a un pez, este alerta a los peces a `Alarm Radius` metros. Si derribas al pájaro, el pez cae y, si llega al agua, se cuenta como "¡PEZ RESCATADO!".

**Pájaros** (árbol de `BirdAI`, por prioridad):
1. Muerto → cae.
2. Llegando → vuela al lago.
3. Aturdido → rebota hacia atrás y se queda quieto `Stun Duration` s (0.7) después de embestirte.
4. Lleva un pez → sube y se aleja; en `Carry Time` s se lo come (dispárale para que lo suelte).
5. Pelea contigo → si te ve a menos de `Detect Range` o si le disparaste (te recuerda `Aggro Memory` s). Te persigue y te embiste: te quita `Damage` de armadura y te empuja con `Knockback Force`.
6. Picada fallida → remonta.
7. Caza → elige un pez a menos de `Hunt Range`, lo acecha en círculos `Stalk Time` s y se lanza en picada.
8. Si no pasa nada de lo anterior → patrulla en círculos sobre el lago.

No te ve si estás más hondo que `Player Hidden Depth` bajo el agua.

### Menú, mapa de niveles, cómics y progreso

**Recorrido completo:**
1. **Menú principal** (escena MainMenu): JUGAR, CONTROLES, AJUSTES (volumen general, música y efectos) y SALIR. De fondo, el **Taller** con una cinemática que se repite (ver [Fondo del menú](#fondo-del-menú-el-taller-y-la-cinemática-del-traje)). **CONTROLES** es el manual del traje: tres paneles (MOVIMIENTO, COMBATE y CÁMARA, EN EL LAGO) con las teclas dibujadas como teclas y el ratón con el botón que se usa.
2. **Elige modo**:
   - **HISTORIA** (1 jugador): abre el mapa de niveles. La tarjeta muestra tus estrellas y cuántos niveles completaste.
   - **SUPERVIVENCIA**: oleadas sin fin en el mismo lago (ver [Modo Supervivencia](#modo-supervivencia-oleadas-sin-fin)). La tarjeta muestra tu récord de oleadas.
   - **COOPERATIVO**: hasta 4 jugadores en línea con código de sala (ver [Modo Cooperativo](#modo-cooperativo-en-línea-salas-de-4-con-código)).
3. **Mapa de niveles**: 20 nenúfares en zigzag, agrupados en los 4 bloques del GDD.
   - Solo puedes jugar los niveles **desbloqueados**: al principio solo el 1, y cada victoria desbloquea el siguiente (de uno en uno).
   - Cada nivel muestra su número, sus estrellas, un candado si está bloqueado y las etiquetas **JEFE** y **TALLER**.
   - El nivel que te toca jugar late y tiene un anillo. Al hacer clic en uno, la ficha de la derecha muestra nombre, descripción, estrellas, peces, oleadas y aves, con los botones **JUGAR** y **VER CÓMIC** (si tiene cómic antes).
   - **ARCHIVO DE AVES** (arriba a la derecha): abre el Archivo. Un aviso amarillo muestra cuántas especies nuevas no has abierto.
   - **Archivo de aves** (`MainMenu.Archive.cs` + `BirdArchive.cs`): una ficha por cada especie que aparece en el catálogo de niveles, en el orden en que te las encuentras.
     - Una especie se **registra sola la primera vez que aparece en combate** (aviso "NUEVA AVE EN EL ARCHIVO" en el juego).
     - Las no vistas salen como **???** con el nivel donde aparecen y el boceto apagado.
     - Cada ficha tiene:
       - El **boceto holográfico** del ave, que se dibuja con una línea de escaneo.
       - Barras de **vida, velocidad, daño y vista**, sacadas del archivo Ave.
       - El **estilo de combate** y etiquetas (BLINDADA, A DISTANCIA, BUCEA, EN GRUPO…).
       - Cómo caza, cómo pelea y un consejo.
       - En los jefes, sus **ataques fuertes**.
       - Cuántas has derribado.
     - Flechas arriba/abajo para recorrer la lista; Esc vuelve al mapa.
     - Los textos de cada especie están en `Assets/Scritps/Data/BirdArchive.cs` (según la habilidad o el tipo de jefe del Ave).
4. **Cómic de antes** (`Comic Before`): solo la primera vez que juegas ese nivel, ya sea desde el mapa o con SIGUIENTE NIVEL. Después se puede ver con "VER CÓMIC".
5. **El lago** (SampleScene) con los datos del nivel elegido.
6. **Resultado**:
   - Victoria: estrellas animadas, peces a salvo, aves abatidas y peces rescatados. Botones **SIGUIENTE NIVEL**, **REPETIR** y **MAPA**. Si el nivel tiene `Workshop After`, avisa que ahí irá el Taller (todavía no existe).
   - Derrota (o traje destruido): **REINTENTAR** y **MAPA DE NIVELES**.
7. **MAPA** vuelve al menú, directamente a la pantalla del mapa.

**Pausa (Esc)**: CONTINUAR, REINICIAR NIVEL, MAPA DE NIVELES y MENÚ PRINCIPAL.

**Ejes de movimiento solo de teclado**: en Project Settings > Input Manager, *Horizontal* y *Vertical* leen únicamente A/D, W/S y las flechas. Se quitaron las entradas de joystick que Unity trae por defecto: leían el eje de **cualquier** mando o aparato conectado (un mando con deriva, un volante, pedales, una palanca o un mando virtual como DS4Windows, vJoy o el de Steam), y en una PC con uno de esos el pez giraba solo a la izquierda sin parar y los menús se movían solos (un deslizador de volumen seleccionado bajaba solo). No las vuelvas a agregar.

**Botones con teclado**: Enter o clic. **Espacio no pulsa botones** (se quitó del eje *Submit* en Project Settings > Input Manager, porque es el propulsor). Los botones del resultado y de "TRAJE DESTRUIDO" esperan medio segundo antes de responder, para no pulsarlos sin querer mientras juegas.

**Bucear hasta el fondo**: manteniendo **Ctrl** bajo el agua el pez baja de a poco (**Dive Speed**, 5 m/s) hasta el
fondo del lago (deja **Floor Clearance**, 0,9 m); al soltar vuelve a subir despacio (**Dive Rise Speed**, 2,5 m/s). El
propulsor (Espacio) lo saca rápido como siempre. Las aves no ven al pez muy hondo (salvo las que bucean).

**Esferas de munición** (`AmmoPickup`): se ven como un disparo de agua del pez, pero grande, **brillante y celeste**: la
esfera con el mismo material del disparo, una capa de energía celeste que late, un halo de luz, tres chispas que giran
alrededor dejando una estela y chispas que suben. Cada una **llena el cargador entero** (60 balas, en todos los modos).

**Visor de cómics** (`ComicViewer`): a **pantalla completa**. Cada viñeta ocupa toda la pantalla (con franjas negras si la proporción no coincide), entra con un fundido y se acerca muy despacio, como una cámara; el recuadro de narración va arriba a la izquierda del dibujo (esa esquina se deja libre al dibujar) y el título, los puntos y los botones van en las franjas. Clic, Espacio, Enter o flecha derecha: siguiente viñeta; flecha izquierda: la anterior; Esc o **SALTAR**: lo cierran. Una viñeta sin dibujo sale en blanco con el texto "VIÑETA 2 DE 6" para saber dónde va cada dibujo.
- **Música de cada cómic** (campo **Music** del cómic): vacío = "Historia" (Cuentos del lago); los de antes de un jefe usan "Amenaza"; el final usa "Creditos" con **Keep Music** marcado (sigue sonando en los créditos). Al cerrar el cómic vuelve la música que sonaba antes (o el silencio después de la fanfarria de victoria).
- **Volver a verlos**: en la ficha de cada nivel del mapa, **VER CÓMIC** abre el de antes; cuando ya ganaste el nivel aparece también el de después (con los dos, los botones dicen **CÓMIC: ANTES** y **DESPUÉS**).

**Créditos del final** (`CreditsRoll`, nombres en `Assets/Resources/Creditos.txt`): al ganar el **último nivel** del catálogo en la Historia (de un jugador), después del cómic final. Es una cinemática sobre el lago: el pez está bajo el agua, enciende el propulsor y **sale volando del lago** (salpicadura), y después **vuela en círculos alrededor del lago** inclinándose en la curva; la cámara lo mira salir desde casi a ras del agua y luego lo sigue (por detrás, de costado y al final desde lo alto, con todo el lago en calma), mientras los nombres suben por el centro con franjas de cine y suena "El lago a salvo"; al final, fundido a negro con **GRACIAS POR JUGAR** y aparece el resultado del nivel. El tiempo corre normal durante los créditos (el cardumen nada, el agua se mueve). Esc o **SALTAR** los terminan. Como la cinemática de oleada, no cambia de cámara: la del jugador mezcla la pose que calcula `CreditsRoll` (`GameDirector.InCinematic` es true y el HUD se esconde).
- **Para cambiar los nombres**: edita `Creditos.txt` (`[LOGO]` el título del juego, `# ` título grande, `## ` sección, una línea sola = un nombre, `### ` texto chico, línea vacía = espacio, `//` = comentario).

**Progreso guardado** (`SaveSystem`): se guarda solo en el archivo `progreso.json`, en `Application.persistentDataPath` (en Windows: `C:\Users\<tú>\AppData\LocalLow\<Company>\<Product>`). Guarda:
- `unlockedLevels`: cuántos niveles están desbloqueados.
- `stars`: la mejor cantidad de estrellas de cada nivel (nunca baja si repites y sacas menos).
- `comicsSeen`: los cómics que ya viste (para no repetirlos solos).
- `upgrades` y `workshopsUsed`: mejoras del traje instaladas y visitas al Taller ya usadas.
- `birdsSeen`: especies de ave que ya viste en combate (por su nombre, el campo `Name` del Ave).
- `birdsViewed`: especies cuya ficha del Archivo ya abriste (las demás salen como NUEVO).
- `birdKills`: aves derribadas por especie, como `"Gaviota:12"`. Se escribe al terminar cada partida.

**Atajos para probar:**
- **F9** en el mapa: desbloquea todos los niveles.
- **F9** en el Archivo de aves: registra todas las especies (para ver todas las fichas).
- **Empezar de cero**: el juego ya no tiene botón para borrar el progreso. Para probar desde cero, borra el archivo `progreso.json` (ver arriba) con el juego cerrado.
- Para probar un nivel sin pasar por el menú: ponlo en **Test Level** del GameDirector y dale Play en SampleScene (no guarda progreso si no está en el catálogo).

### Modo Supervivencia (oleadas sin fin)
El mismo lago, los mismos peces, aves y jefes de la historia, pero las oleadas no se acaban: cada una trae más aves y más
fuertes. Se juega en **tramos de 5 oleadas**: al final de cada tramo hay un jefe y después pasan **tres cosas juntas**:
bajas al **Taller** a elegir una mejora (estilo roguelike), **se repara el traje** (la única vez que te curas) y llega
**1 pez defensor más**. Código: `SurvivalRun` (la partida, que sigue viva entre el lago y el
Taller), `SurvivalWaves` (arma cada oleada) y `GameDirector.Survival.cs` (el flujo en el lago).

**Cómo es una partida**
1. Menú → ELIGE TU MODO → **SUPERVIVENCIA**. Empiezas con el traje **sin mejoras** (las de la historia no cuentan y las
   de la partida no pasan a la historia) y con **50 peces** en el lago desde la primera oleada (en unos 5 cardúmenes,
   uno cada 12 peces, repartidos por el lago).
2. Cuenta atrás de calma (13 s la primera vez, 10 s después) y llega la oleada. Cinemática de llegada en la oleada 1 y
   en las de jefe.
3. **Oleada superada** → la siguiente llega en el mismo lago, **sin reparar el traje**: la armadura que perdiste no
   vuelve hasta el Taller. Por eso en Supervivencia **no se ofrece la mejora Reparación acuática** (curaría nadando).
   El cartel dice después de qué oleada toca el Taller. La munición sí se recarga con las cápsulas y el combustible en
   el agua.
4. **Cada 5 oleadas** (después de vencer al jefe: oleadas 5, 10, 15...) el cartel avisa ("Baja al Taller") y a los
   3,5 s vas al Taller:
   - Es **el mismo Taller de la historia**: las primeras 6 visitas ofrecen los mismos 3 planos que las 6 visitas de la
     historia (`TallerPlan`); desde la 7.ª, 3 planos al azar entre lo que todavía se puede mejorar. Las reglas son las de
     siempre: el nivel II solo si ya tienes el I y nunca algo que ya está al máximo.
   - El mecánico tiene frases propias de Supervivencia (y otras después de un jefe).
   - **INSTALAR** y después **SIGUIENTE OLEADA** vuelve al lago. **SEGUIR SIN MEJORA** (o Esc) vuelve sin instalar nada.
   - Al volver, **el traje está reparado y recargado** (armadura, combustible y munición llenos). Es el único momento
     en que se repara.
   - Con el traje ya al máximo igual se baja al Taller cada 5 oleadas, solo para repararlo.
5. **Los peces cazados no vuelven** entre oleadas. Al vencer una oleada **con jefe** llegan **6 peces nuevos** (sin pasar
   de los 50 del principio).
6. **Pierdes** si el traje se destruye o si cazan el **85 %** de los peces (43 de 50: hay mucho margen para defenderlos). Pantalla final: oleadas
   superadas, hasta qué oleada llegaste, récord, aves derribadas y peces rescatados; **NUEVA PARTIDA** o **MENÚ PRINCIPAL**.
7. El **récord** (más oleadas superadas) se guarda en `progreso.json` (`bestSurvivalWave`) y sale en la tarjeta del menú.
   En la pausa: CONTINUAR, NUEVA PARTIDA y MENÚ PRINCIPAL (volver al menú termina la partida).

**Cómo suben las oleadas** (constantes al principio de `SurvivalWaves.cs`; como el traje no se repara dentro de un tramo,
la cantidad sube más despacio y la oleada 4 de cada tramo es la más dura antes del jefe)

| Oleada | Aves | Vida | Qué llega |
|---|---|---|---|
| 1 | 10–12 | ×1,05 | Gaviotas y martines pescadores: muchas desde la primera |
| 2–4 | 11–13 | ×1,09–1,17 | + garzas (2), charranes (3), pelícanos (4) |
| **5** | jefe + 6–7 | ×1,21 | **La Garza Gris Gigante** → Taller (1.ª mejora) |
| 6–9 | 14–17 | ×1,25–1,37 | + cormoranes (6), serretas (8) |
| **10** | jefe + 9 | ×1,41 | **El Pelícano Saco Sin Fondo** → Taller |
| 11–14 | 18–20 | ×1,45–1,57 | + águilas pescadoras (11): ya están todas las especies |
| **15** | jefe + 10 | ×1,61 | **El Cormorán Rey** → Taller |
| 16–19 | 21–24 | ×1,65–1,77 | más aves fuertes en la mezcla |
| **20** | jefe + 12 | ×1,81 | **La Reina Águila Marina** → Taller |
| 21–25 | 25–28 | +7 % por oleada | 28 aves a la vez es el tope |
| **25, 30, 35, 40** | **2 jefes** + escolta | | dos jefes distintos al azar, cada uno por su lado; +15 % de vida por vuelta |
| **45 en adelante** | **3 jefes** + escolta | | tres jefes distintos a la vez |

- La cantidad: 10 + 0,72 por oleada (± 1), entre 10 y 28 (las oleadas grandes llegan en bandadas de 8 por lados
  distintos). La oleada que sigue a un jefe (la primera después del Taller)
  trae un 15 % menos.
- Cada especie tiene un **tope por oleada** (lo máximo que llega junto en la historia: 5 gaviotas, 3 charranes, 1
  pelícano...) que sube cada 8 oleadas. Las recién llegadas salen más seguido; las gaviotas, cada vez menos; las pesadas
  (garza, pelícano, cormorán, águila), un poco menos.
- Las oleadas salen de la **semilla de la partida**: la misma partida siempre arma las mismas oleadas.
- **Piqueros kamikaze** (aparte de esa cantidad, desde la oleada 1): 1,4 + 0,32 por oleada (1 o 2 al principio, 5
  como mucho jugando solo). En la oleada de respiro, un 15 % menos; en las de jefe, la mitad.

**Grupos por distintos lados** (desde la oleada 2; cada vez más seguido, hasta 3 de cada 4 oleadas):
- **Tenaza**: dos grupos a la vez por lados opuestos.
- **Exploradores**: primero un par de aves livianas; a los 9–12 s un grupo por otro lado y a los 19–23 s otro grupo por
  otro lado más.
- **Escalonada**: tres grupos parecidos por tres lados (a los 0, 10–13 y 20–25 s).
- **Jefes**: cada jefe al frente de su grupo; si hay dos o tres, los otros llegan más tarde por otros lados.
- Cada grupo nuevo avisa en el casco **por qué lado llega respecto a donde miras** (DE FRENTE, POR LA IZQUIERDA, POR LA
  DERECHA, POR DETRÁS). Si derribas a todas antes de tiempo, el grupo siguiente llega a los 3 s (no hay que esperar).
- La oleada no termina hasta que llegaron y cayeron todos los grupos.

**Peces defensores** (solo jugando solo: en el cooperativo en línea no hay): **1 más cada 5 oleadas**, al volver del Taller (ninguno en las oleadas 1-5, 1 en las 6-10, 2 en
las 11-15, 3 en las 16-20... hasta 8). Al volver del Taller todos tienen el traje reparado. No cuentan entre los 50 peces del lago (si cazan a uno no suma a la derrota).

**El casco**: en Supervivencia el panel de misión dice "OLEADA n" y las 5 pastillas son el tramo hasta el próximo jefe
y el Taller (la última, roja, es la del jefe).

**Para probarlo sin pasar por el menú**: en el `GameDirector` marca **Test Survival** y dale Play en la escena del lago.

**Las 5 oleadas son fijas en el código** (`SurvivalWaves.WorkshopEvery`, igual a `BossEvery`): no hay campo en el
Inspector a propósito. Antes hubo uno (`Survival Workshop Every`) y una escena guardada con el valor viejo (1) mandaba al
Taller después de cada oleada.

| Campo del GameDirector (Supervivencia) | Defecto | Qué hace |
|---|---|---|
| Test Survival | ✘ | Play directo en la escena = partida de Supervivencia |
| Survival Lake Fish | 50 | Peces del lago al empezar (tipos del último nivel de la historia; un cardumen cada 12 peces) |
| Survival Loss Share | 0.85 | Pierdes si cazan este porcentaje |
| Survival New Fish Per Boss | 6 | Peces nuevos al vencer una oleada con jefe |

Estos tres campos se llamaban `Survival Fish`, `Survival Loss Fraction` y `Survival Fish Per Boss` (28, 0,75 y 3). Se
renombraron a propósito: la escena tenía guardados los valores viejos y con el nombre nuevo toma los de ahora.
| Survival Calm | 10 s | Calma antes de cada oleada (+3 s en la primera) |

### Modo Cooperativo en línea (salas de 4 con código)
Hasta **4 peces** juegan juntos Supervivencia (las mismas oleadas sin fin, jefes y grupos por distintos lados) en el
mismo lago. Código: carpeta `Assets/Scritps/Coop` (`CoopSession` la sala y la red, `CoopLobby` la sala de espera,
`CoopGame` la partida, `CoopRemotePlayer` el pez de cada compañero) y las partes `*.Network.cs` / `*.Coop.cs`.
Usa **Netcode for GameObjects 2.14** y **Multiplayer Services 2.5** (Lobby + Relay) de Unity, ya agregados en
`Packages/manifest.json` (Unity los descarga solo al abrir el proyecto).

**Cómo se juega**
1. Menú → ELIGE TU MODO → **COOPERATIVO**. Escribe **TU NOMBRE**.
2. **CREAR SALA**:
   - **EN LÍNEA**: por internet. Te da un **código de 6 letras** para pasarles a tus amigos.
   - **RED LOCAL**: misma Wi-Fi, sin servicios de Unity. El código empieza con L (lleva la IP del anfitrión).
3. **UNIRSE**: escribe el código que te pasaron y pulsa UNIRSE (sirve para los dos tipos de sala).
4. **La sala de espera es el Taller**: los 4 peces aparecen **en fila delante de la cámara**, cada uno en su pedestal
   con su color (naranja, verde, violeta, turquesa), su nombre y si está **LISTO**. Las casillas vacías muestran
   "ESPERANDO JUGADOR". Arriba está el **CÓDIGO DE SALA** con el botón **COPIAR**.
   - Los demás pulsan **¡LISTO!**; el anfitrión pulsa **EMPEZAR** cuando todos están listos (también puede empezar solo).
   - **SALIR** (o Esc) vuelve al menú. Si sale el anfitrión, la sala se cierra para todos.
5. **En el lago**: cada uno maneja su pez. Ves a tus compañeros con su color y su nombre encima, y sus disparos.
   - Arriba a la derecha, la lista del equipo: nombre y armadura de cada compañero (o CAÍDO).
   - Las aves persiguen a **cualquiera** de los jugadores: se reparten, cambian al más cercano y a veces van por el
     que les disparó.
   - No hay cinemáticas de llegada (nadie se queda quieto mientras los demás juegan) y la **pausa no detiene el
     juego**: solo tus controles (dice "El juego sigue mientras estás en pausa").
   - **Si tu traje se destruye**, sigues **mirando a tus compañeros** (clic o Espacio para cambiar de compañero) y
     **vuelves a la pelea al terminar la oleada**, junto a un compañero y con media armadura. Se pierde si **caen
     todos** o si cazan demasiados peces.
6. **Cada 5 oleadas, todos al Taller**: **cada uno elige su propia mejora** (las mejoras son de cada jugador y solo
   para esa partida) y espera a los demás ("ESPERANDO A TUS COMPAÑEROS 2/4"); cuando todos terminan, vuelven
   juntos al lago con el traje reparado. **En el cooperativo no hay peces defensores**: solo los jugadores.
7. **Fin de la partida**: oleadas superadas, aves derribadas y peces. El anfitrión elige **NUEVA PARTIDA** o
   **VOLVER A LA SALA**; cualquiera puede **SALIR DE LA SALA**. Las partidas cooperativas no cambian el récord de
   Supervivencia (el Archivo de aves sí cuenta las aves que derribó cada uno).

**Más jugadores, más difícil** (`SurvivalWaves.Build(n, semilla, jugadores)`, constantes `...PerPlayer` al principio
de `SurvivalWaves.cs`; cuenta los jugadores de la sala al armar cada oleada). Por cada jugador extra:
- **+55 % de aves** y la cantidad **crece un 25 % más rápido** de oleada en oleada (el tope sube 7 aves por jugador).
- **+70 % de piqueros kamikaze** (tope: 5 por jugador).
- Aves con **+10 % de vida** y jefes con **+35 %** (si no, cuatro trajes los bajan en segundos).

| Jugadores | Aves oleada 1 | Oleada 4 | Oleada 9 | Tope | Kamikazes (oleada 1 → 9) | Vida aves / jefes |
|---|---|---|---|---|---|---|
| 1 | 4–5 | 6 | 9 | 18 | 1 → 3–4 | ×1 / ×1 |
| 2 | 7 | 10–11 | 16 | 25 | 2 → 6 | +10 % / +35 % |
| 3 | 10 | 15–16 | 25 | 32 | 2–3 → 8 | +20 % / +70 % |
| 4 | 13 | 21 | 35 | 39 | 3 → 10–11 | +30 % / +105 % |

El cartel de cada oleada dice "COOPERATIVO" y, al volver del Taller, "Más jugadores, más aves".

**Cómo funciona por dentro**
- **El anfitrión simula todo** (oleadas, aves, peces, cápsulas) igual que en Supervivencia y manda:
  cuando algo aparece o muere (mensajes seguros); dónde están las aves (10 veces por segundo) y los peces (7 por
  segundo) en mensajes rápidos; el estado del juego (oleada, cuenta atrás, peces, hora del día); los carteles,
  avisos y sonidos; y a cada jugador, los golpes, empujones y corrientes que recibe.
- **En los demás jugadores** las aves, los peces y las cápsulas son "marionetas": el mismo modelo,
  colisionador y vida (así la mira, los misiles y los disparos funcionan igual), pero no piensan: siguen lo que
  manda el anfitrión, suavizado.
- **Munición**: en todos los modos el cargador es de **60** y cada esfera de munición lo **llena entero**
  (`PlayerShooting.MaxAmmoAll`, `AmmoPickup`); en cooperativo las esferas se agarran desde un poco más lejos.
- **Estilos** (menú COOPERATIVO > **ESTILOS**): cada jugador elige los colores de su pez y de su traje (ver
  [Estilos](#estilos-skins-del-pez)); viaja con su nombre (Hello y Roster) y los demás lo ven así en la sala y en el
  lago. Con el estilo Original se sigue usando el color de su casilla.
- **Los caídos vuelven**: el que cae mira a los demás hasta que termina la oleada; al superarla, todos los caídos
  vuelven a la pelea junto a un compañero, con **media armadura** (GameDirector > Cooperativo > Coop Revive Armor;
  mensaje `CoopOp.Revive` del anfitrión). Si caen todos a la vez, se pierde como antes.
- **Cada jugador maneja su pez** y manda cómo está 20 veces por segundo. Sus disparos se ven en las otras pantallas
  (copias que no hacen daño). Si le da a un ave, se ve el golpe al instante y el anfitrión le quita la vida de verdad.
- Los golpes de las aves a un compañero se calculan en el anfitrión y le llegan al dueño, que los recibe en su pez
  de verdad (con su esquive, su escudo y su armadura).
- Todo viaja en un solo mensaje con nombre de Netcode ("FOW") con un byte que dice qué es (`CoopProtocol.cs`). No hay
  prefabs de red: la red (NetworkManager) se crea sola por código.

**Configuración (una sola vez, para EN LÍNEA)**
- El proyecto ya está vinculado a Unity Cloud (Edit > Project Settings > Services muestra el proyecto "Fish Out of
  Water"). Si no lo está, vincúlalo ahí con tu cuenta de Unity.
- En el panel de Unity Cloud (cloud.unity.com) del proyecto, activa **Lobby** y **Relay** (son gratis hasta un
  límite amplio). Sin eso, CREAR SALA EN LÍNEA da un mensaje que dice qué falta; **RED LOCAL funciona igual**.
- Las computadoras que juegan necesitan internet; no hace falta abrir puertos (Relay hace de puente).

**Cómo probarlo con 4 jugadores en una sola computadora**
- **Multiplayer Play Mode** (ya agregado): Window > Multiplayer > Multiplayer Play Mode, activa los Player 2, 3 y 4
  y dale Play. Se abren hasta 4 ventanas del juego: en una crea la sala y copia el código; en las otras, únete.
- O haz una build (File > Build Profiles) y ábrela varias veces junto con el editor. Con RED LOCAL en la misma
  computadora el código lleva tu IP local y funciona igual.

**Lo que todavía no se ve en las pantallas de los compañeros** (en el anfitrión sí)
- Los efectos especiales de los jefes que no son disparos (las olas de la Garza, los remolinos, el saco del
  Pelícano): el jefe se mueve, ataca y hace daño igual, pero esos efectos solo los ve el anfitrión.
- Los misiles de los compañeros (sí hacen daño; solo no se ve la estela del misil ajeno).
- Las marcas del sonar sobre las aves que cazan (en el anfitrión sí).
- No hay chat de voz.

---

## 5. Inspector: GameDirector

El GameDirector ya **no tiene listas de peces, aves ni oleadas**: todo eso vive en los archivos de datos (más abajo). En el Inspector solo queda lo que es igual para todos los niveles.

### Referencias
| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Player** | — | PlayerBase | El jugador. Si está vacío, lo busca solo |
| **Lake** | — | LakeVolume (del mismo objeto) | Describe el lago para las IA. Si está vacío, lo busca o lo agrega |

### Nivel de prueba
| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Test Level** | vacío | Nivel_01 | Nivel que se juega al dar Play **directo en SampleScene**. Desde el menú se juega el que elijas en el mapa |

### Llegada de las aves
| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Arrival Distance** | 120 | 120 | A cuántos metros del centro del lago aparecen |
| **Arrival Height** | 45 | 45 | Altura a la que aparecen |
| **Arrival Yaw** | -1 | -1 | Dirección de llegada en grados (0 = desde +Z). -1 = aleatoria |
| **Flock Size** | 8 | 8 | Las oleadas grandes llegan en bandadas de este tamaño, cada una por otro lado |

### Dificultad
| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Bird Count Multiplier** | 2.5 | 2.5 | Las oleadas de la Historia traen esta cantidad de veces más aves que las del nivel (los jefes no se multiplican) |
| **Extra Birds Per Wave** | 3 | 3 | Aves extra en cada oleada de la Historia, además del multiplicador |
| **Max Birds Per Wave** | 40 | 40 | Tope de aves en una oleada de la Historia |
| **Early Level Extra Birds** | 10 | 10 | Refuerzo de los primeros niveles: aves extra por oleada en el nivel 1 (baja hasta 0) |
| **Early Levels** | 8 | 8 | Nivel en el que el refuerzo de los primeros niveles llega a 0 |
| **Final Bird Scale** | 0.7 | 0.7 | Escala final de la cantidad de aves de la Historia (0,7 = un 30 % menos) |

### Cooperativo
| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Coop Revive Armor** | 0.5 | 0.5 | Al terminar cada oleada, los compañeros caídos vuelven a la pelea con esta parte de la armadura |
| **Ammo Pickup Scale** | 1.6 | 1.6 | Cápsulas de munición en el lago = Ammo Pickups × esto |
| **Pickup Respawn Scale** | 0.65 | 0.65 | Las cápsulas vuelven en Pickup Respawn Time × esto |

### Cinemática de inicio (`LaunchCinematic`)
Al empezar un nivel de la Historia o la Supervivencia (de un jugador; en cooperativo no), el pez está en el fondo del
lago y sale disparado hacia el cielo con el propulsor: la cámara empieza bajo el agua a su lado, cruza la superficie con
él (salpicadura) y lo mira subir desde casi a ras del agua; arriba se le devuelve el control, en el aire y todavía
subiendo. Dura unos 4 s; Espacio o Enter la saltan. Como las demás cinemáticas, no cambia de cámara (la del jugador mezcla
la pose) y el HUD se esconde mientras tanto.

| Campo | Defecto | Qué hace |
|---|---|---|
| **Play Launch Intro** | ✔ | La cinemática al empezar |
| **Launch Intro > Depth / Height** | 3.5 / 9 | Metros bajo el agua donde empieza y sobre el agua hasta donde sube |
| **Launch Intro > Underwater / Rise / Climb Time** | 1.1 / 0.8 / 1.4 | Segundos bajo el agua, hasta romper la superficie y subiendo |
| **Launch Intro > Blend Out / Exit Speed** | 0.9 / 3 | Vuelta a la vista del jugador (s) y velocidad hacia arriba con la que recibe el control (m/s) |

### Cinemática de llegada
| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Play Arrival Cinematic** | ✔ | ✔ | Muestra la cinemática de la bandada llegando |
| **Cinematic Only First Wave** | ✘ | ✔ | Solo en la primera oleada |
| **Cinematic Duration** | 6.5 | 6.5 | Segundos de la cinemática, repartidos entre los tres planos (sin contar la entrada de 0.9 s y la vuelta de 0.7 s) |
| **Cinematic Shots** | — | — | Encuadre de cada plano (abajo) |

La cinemática (`WaveCinematic`) son **tres planos seguidos**, con cortes como en una película:
1. **Plano general**: a ras del agua, de lado y algo por detrás del jugador, girando despacio; el jugador abajo y la bandada arriba.
2. **Bandada**: la cámara va por delante de las aves, a un lado, y las ve venir de frente (se acercan durante el plano, con
   un poco de inclinación). Abajo a la izquierda sale el rótulo **AVES DETECTADAS · 4 × GAVIOTA · 2 × CHARRÁN** (o JEFE DETECTADO).
3. **Sobre el hombro**: detrás del jugador mirando a la bandada, acercándose; de ahí vuelve a la vista normal.

Tiene un temblor suave de cámara en mano. Con ESPACIO, ENTER o clic se salta (el aviso sale en la barra negra de abajo).
Si una oleada no tiene aves o dura menos de 2.5 s, no hay plano de bandada.

**Cinematic Shots** (todo se ajusta en el Inspector):

| Campo | Defecto | Qué hace |
|---|---|---|
| **Shot Weights** | (0.34, 0.3, 0.36) | Cuánto dura cada plano: x = general, y = bandada, z = sobre el hombro |
| **Wide Distance / Wide Height** | 13 / 1.3 | Distancia al jugador y altura sobre el agua del plano general |
| **Wide Angle / Wide Orbit** | 38 / 16 | Ángulo alrededor del jugador al empezar (0 = justo detrás) y cuánto gira durante el plano |
| **Wide Fov** | 54 | Zoom del plano general (se cierra 4° durante el plano) |
| **Flock Ahead / Flock Side / Flock Up** | 18 / 8 / 2 | Dónde va la cámara respecto a la bandada (por delante, a un lado, arriba) |
| **Flock Fov / Flock Roll** | 48 / 6 | Zoom e inclinación del plano de la bandada |
| **Shoulder Back / Side / Up** | 5.5 / 2.4 / 3.2 | Posición del plano sobre el hombro |
| **Shoulder Push** | 2.5 | Metros que se acerca durante ese plano |
| **Handheld** | 0.35 | Temblor de cámara en mano (grados) |
| **Show Caption** | ✔ | Muestra el rótulo de las aves |

**Verlo sin darle Play**: con el **GameDirector seleccionado**, la vista de escena dibuja las tres cámaras (celeste = general,
amarillo = bandada, rosa = sobre el hombro). La línea va del inicio al final de cada plano y la pirámide es el encuadre a
mitad del plano. La bandada naranja es un ejemplo: viene desde **Arrival Yaw** (si es aleatoria, desde el norte) a medio
camino del lago. En el menú **⋮** del componente GameDirector:
- **Cinemática: ver plano 1 / 2 / 3**: pone la vista de escena justo en ese encuadre y con su zoom.
- **Cinemática: devolver la vista de escena normal**: deja el zoom de la vista de escena en 60°.

### Munición
| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Ammo Pickups** | 6 | 6 | Cápsulas en el lago al mismo tiempo |
| **Ammo Per Pickup** | 10 | 10 | Balas que da cada cápsula |
| **Pickup Respawn Time** | 12 | 12 | Segundos hasta que aparece otra al recoger una |
| **Underwater Pickup Chance** | 0.4 | 0.4 | Probabilidad de que aparezca bajo el agua (si no, flota) |

### Efectos
| Campo | En escena | Qué hace |
|---|---|---|
| **Fx Material Template** | material de partículas | Base para las partículas de las cápsulas |
| **Bird Hit Prefab** | prefab | Efecto al dispararle a un pájaro |
| **Bird Death Prefab** | prefab | Efecto al morir un pájaro |
| **Pickup Collect Prefab** | prefab | Efecto al recoger una cápsula |

### Archivos de datos: Niveles, Aves, Peces y Cómics
Se crean con **clic derecho en una carpeta > Create > Fish Out Of Water > Nivel / Ave / Pez / Cómic** y se editan en el Inspector como cualquier archivo.

| Archivo | Carpeta | Qué contiene |
|---|---|---|
| **Nivel** (`LevelDefinition`) | `Data/Niveles` | Peces, oleadas, estrellas, marcas del mapa y cómics de un nivel |
| **Ave** (`BirdDefinition`) | `Data/Aves` | Un campo **Bird** con el modelo y los valores del ave |
| **Pez** (`FishDefinition`) | `Data/Peces` | Un campo **Fish** con el modelo y los valores del pez |
| **Cómic** (`ComicDefinition`) | `Data/Comics` | Título y lista de viñetas (dibujo + texto) |
| **Catálogo de niveles** (`LevelCatalog`) | `Resources/LevelCatalog` | La lista **ordenada** de niveles del modo Historia. El mapa muestra estos, en este orden |

**Campos de un Nivel**

| Campo | Defecto | Qué hace |
|---|---|---|
| **Number** / **Display Name** | 1 / "Nivel 1" | Número y nombre (sale en el mapa, al empezar y en el resultado) |
| **Description** | — | Texto corto de la ficha del mapa |
| **Fish** | vacío | Lista de peces: **Type** (un archivo Pez) y **Count** (cuántos) |
| **Schools** | 3 | Número de cardúmenes |
| **Max Fish Loss Fraction** | 0.7 | Pierdes si cazan este porcentaje de peces (en el juego se le suma un **10 %**, sin pasar del 90 %: ver abajo) |
| **Waves** | vacío | Oleadas, en orden. Cada una: **Delay Before** (segundos de calma antes), **Birds** (lista de **Type** = un archivo Ave + **Count**) y **Health Multiplier** |
| **Time Of Day** | Día | Hora en que se juega: Día, Tarde, Atardecer, Noche o Amanecer (cielo, luz, sol o luna; fija todo el nivel) |
| **Is Boss Level** | ✘ | Marca el nivel con "JEFE" en el mapa |
| **Workshop After** | ✘ | Marca "TALLER" en el mapa y avisa al ganar (el Taller todavía no existe) |
| **Comic Before** | vacío | Cómic que se ve antes de jugarlo la primera vez (se puede repetir con "VER CÓMIC") |
| **Comic After** | vacío | Cómic que se ve al ganarlo la primera vez |
| **Two Stars** / **Three Stars** | 0.6 / 0.9 | Porcentaje de peces salvados para 2 y 3 estrellas (ganar = al menos 1) |

**Los 20 niveles** siguen la progresión del GDD:

| Bloque | Niveles | Peces | Pierdes con | Aves por oleada | Jefe | Taller después de |
|---|---|---|---|---|---|---|
| 1 · La llegada | 1–5 | 16 | 80 % | de 2/3/4 a 3/4/6 | Nivel 5 | 3 |
| 2 · La orilla | 6–10 | 20 | 75 % | de 4/5/6 a 5/6/8 | Nivel 10 | 6 y 9 |
| 3 · Bajo el agua | 11–15 | 24 | 70 % | de 5/7/8 a 6/8/10 | Nivel 15 | 12 y 15 |
| 4 · Los cielos | 16–20 | 28 | 65 % | de 7/9/10 a 8/10/12 | Nivel 20 | 18 |

- **Margen para perder** (`GameDirector.StoryLossBonus`, 0,1): al porcentaje de cada nivel (70/65/60/55 %) se le
  suma un 10 % (tope `MaxLossFraction`, 90 %), así hay que dejar cazar más peces para perder y hay más tiempo para
  defenderlos. Es la columna "Pierdes con" de arriba y lo que dice el mapa ("Pierdes si cazan el X %").

- **Dificultad (GameDirector > Dificultad)**: cada oleada de la Historia trae **2,5 veces** las aves del nivel **+ 3**
  (tope 40 por oleada; los jefes no se multiplican y las extra son de las mismas especies de la oleada), y los
  **primeros niveles** tienen un refuerzo: **+10 aves por oleada en el nivel 1**, que baja de a poco hasta 0 en el nivel
  8 (**Early Level Extra Birds** y **Early Levels**). Al final todo se multiplica por **Final Bird Scale** (0,7: un 30 %
  menos). Así el nivel 1 tiene 13, 15 y 16 aves; el 2, 12, 14 y 17; el 4, 12, 15 y 20; el 19, 16, 20 y 28. Las oleadas grandes llegan en **varias bandadas de 8**
  por lados distintos (0°, +40°, -40°, +80°...). Con tantas aves hay **1,6 veces más cápsulas** de munición y vuelven más
  rápido (×0,65 del tiempo). Para bajarla o subirla: **Bird Count Multiplier**, **Extra Birds Per Wave** y **Max Birds
  Per Wave** (1 / 0 = como dicen los niveles).
- La vida de las aves sube 5 % por nivel, y la tercera oleada lleva 15 % más.
- Cada bloque suma especies nuevas (gaviota y martín pescador al principio; garza, cormorán y serreta en la orilla y bajo el agua; pelícano y águila pescadora en los cielos). En los niveles de jefe, la tercera oleada trae al jefe del bloque (ver [Jefes](#jefes-birdaibosscs)).
- Cómics (dibujos 2D de caricatura, 34 viñetas): origen antes del nivel 1; el Taller en la primera visita; antes y después de los jefes 5, 10 y 15; antes del jefe 20 y el final después del nivel 20.

**Para agregar un nivel:** duplica uno (Ctrl+D), cámbiale los datos y súmalo al final de la lista **Levels** de `Resources/LevelCatalog`.
**Para un ave nueva:** duplica una de `Data/Aves` (por ejemplo `Ave_Gaviota`), cambia el modelo y los valores, y úsala en las oleadas. Su **Ability** decide cómo pesca y cómo pelea.

**Valores de un Pez** (campo **Fish**; ejemplo: Pez_Naranja)

| Campo | Defecto | En Pez_Naranja | Qué hace |
|---|---|---|---|
| **Name** | "Pez" | Pez naranja | Nombre (para los objetos creados) |
| **Model** | — | PezNormal.fbx | Tu modelo. Sin modelo se usa una cápsula de prueba |
| **Model Rotation** | (90, 0, 0) | (90, 0, 0) | Rotación para que la cabeza mire hacia adelante (+Z). (90,0,0): cara hacia abajo; (-90,180,0): cara hacia arriba |
| **Model Offset** | (0, 0, 0) | (0, 0, -0.18) | Desplaza el modelo para centrarlo en la esfera del pez |
| **Model Scale** | 28 | 28 | Escala del modelo |
| **Material Override** | — | PezNormal | Material que reemplaza a todos los del modelo (así cambias el color por especie) |
| **Animator Controller** | — | PezNado | Animación de nado. Si lo pones, se apaga el coleteo por código y la animación se acelera cuando huye |
| **Procedural Wiggle** | ✔ | ✔ | Coleteo por código (solo si no hay Animator Controller) |
| **Wiggle Amount** | 14 | 14 | Grados del coleteo por código |
| **Collider Radius** | 0.7 | 0.7 | Radio de la esfera del pez (para atraparlo, rescatarlo, etc.) |
| **Speed Multiplier** | 1 | 1 | Multiplica la velocidad de nado y de huida |
| **Stamina Multiplier** | 1 | 1 | Multiplica cuánto aguanta escondido en lo profundo |

**Valores de un Ave** (campo **Bird**; ejemplo: Ave_Gaviota)

| Campo | Defecto | En Ave_Gaviota | Qué hace |
|---|---|---|---|
| **Name** | "Ave" | Gaviota | Nombre (en los jefes, el de la barra de vida) |
| **Model** | — | Ave_Gaviota.fbx | Tu modelo. Sin modelo se usa una cápsula de prueba |
| **Model Rotation / Offset / Scale** | (0,0,0) / (0,0,0) / 1 | (0,0,0) / (0,0,0) / 1.35 | Para que el pico mire hacia +Z, centrarlo y su tamaño (aves comunes: 1.35; jefes: 3 a 3.4). Si cambias la escala, cambia también Collider Radius / Center en la misma proporción |
| **Material Override** | — | Ave_Gaviota | Material que reemplaza al del modelo |
| **Animator Controller** | — | vacío | Animación de vuelo. Si lo pones, se apaga el aleteo por código |
| **Procedural Wing Flap** | ✔ | ✔ | Aleteo por código rotando las alas |
| **Wing Bones / Talon Bones** | … | L_wing,R_wing / LeftFoot,RightFoot | Alas que aletean y punto donde cuelga el pez atrapado |
| **Collider Radius / Center** | 1.3 / (0,0.3,0) | 1.289 / (0,0,0.203) | Esfera del ave (para que la golpeen tus balas) |
| **Health** | 40 | 45 | Vida (se multiplica por el `Health Multiplier` de la oleada; los jefes no) |
| **Speed Multiplier** | 1 | 1.1 | Multiplica todas sus velocidades |
| **Damage** | 15 | 10 | Armadura que te quita al golpearte (sus proyectiles hacen una parte) |
| **Detect Range** | 26 | 26 | Distancia a la que te ve y te ataca (× 1.25) |
| **Carry Time** | 3.5 | 4 | Segundos que tarda en comerse un pez atrapado (el tiempo que tienes para rescatarlo) |
| **Attack Reach** | 2.6 | 2.99 | Distancia a la que te golpea |
| **Ability** | None | SurfaceSnatch | Cómo pesca **y cómo pelea** (ver [Cómo pelea cada ave](#cómo-pelea-cada-ave-birdaicombatcs)) |
| **Catch Radius / Catch Depth / Stalk Altitude** | 2.4 / 2 / 9 | 2.4 / 1.2 / 6 | Alcance para atrapar, profundidad máxima y altura al acechar |
| **Scoop Count / Underwater Time** | 3 / 4 | 1 / 4 | Pelícano: peces por bocado. Buceadores: segundos bajo el agua |
| **Boss** | None | None | Si es un jefe (barra de vida, fases y ataques propios) |
| **Vulnerable Time / Vulnerable Damage Multiplier** | 2.5 / 2 | — | Jefes: pausa después de cada ataque fuerte, y cuánto daño extra recibe en ella |
| **Reinforcements / Reinforcement Count** | — / 3 | — | Reina Águila: aves que llama en cada cambio de fase |

**Campos de un Cómic:** **Title** (sale arriba del visor) y **Panels**, la lista de viñetas. Cada viñeta tiene **Image** (el dibujo; vacío = viñeta en blanco) y **Caption** (texto del recuadro amarillo; vacío = sin recuadro). Para poner tus dibujos: importa la imagen, cambia su *Texture Type* a **Sprite (2D and UI)** y arrástrala a **Image**.

---

## 6. Inspector: agua

### LakeVolume (en GameDirector)
| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Water** | — | Lago_Agua | El agua del lago. Vacío = busca la primera LakeWater |
| **Edge Margin** | 4 | 4 | Distancia mínima a la orilla para los puntos de nado (peces, cápsulas, cardúmenes) |
| **Min Water Depth** | 1.2 | 1.2 | Profundidad mínima para que una zona cuente como lago |

Le da a las IA: nivel de la superficie, altura del fondo, centro y radio del lago, y puntos válidos para nadar.

### LakeWater (en Lago_Agua)
**Uso:** pon el objeto dentro del hueco del lago. **Su posición Y es el nivel del agua**. Muévelo o usa los botones del Inspector:
- **Reconstruir agua**.
- **Ajustar altura al hueco**: lo sube hasta justo antes de desbordar, menos `Auto Height Margin`.

El Inspector también muestra el nivel, el área, la profundidad máxima, los vértices y avisos si el agua se desborda fuera del hueco. No lo rotes ni lo escales.

| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Cell Size** | 2 | 2 | Tamaño de cada celda de la malla (m). Más pequeño = orilla más precisa y más polígonos |
| **Max Extent** | 400 | 400 | Hasta qué distancia busca agua desde el objeto (m) |
| **Shore Overlap** | 2 | 2 | Celdas que la malla se mete bajo la orilla (evita huecos en el borde) |
| **Ground Mask** | Everything | Everything | Capas que cuentan como suelo donde no hay Terrain |
| **Auto Height Margin** | 1.5 | 1.5 | Margen bajo el desborde para "Ajustar altura al hueco" |
| **Splash Material Template** | — | material de partículas | Base de las partículas de salpicadura |
| **Splash Color** | celeste | celeste | Color de las salpicaduras |
| **Big Splash Prefab** | — | prefab de salpicadura | Efecto extra en golpes fuertes |
| **Big Splash Threshold** | 0.55 | 0.55 | Qué tan fuerte debe ser el golpe (0–1) para usar el efecto extra |

Todo lo que cruza la superficie con `WaterInteractor` (jugador, peces, pájaros y balas) hace anillos en el shader y salpicaduras.

### Material AguaLago (shader StylizedLakeWater)
| Propiedad | Valor | Qué hace |
|---|---|---|
| Color poco profundo (orilla) | azul claro, alfa 0.55 | Color del agua donde es poco profunda |
| Color profundo | azul marino, alfa 0.93 | Color donde es profunda |
| Profundidad del color profundo | 6 m | A qué profundidad ya se ve el color profundo |
| Color visto desde abajo | celeste, alfa 0.55 | Color de la superficie vista desde dentro del agua |
| Color / Concentración / Intensidad del brillo | celeste / 3 / 0.7 | Brillo de borde estilo traje (fresnel) |
| Color / Ancho / Brillo de la espuma | celeste / 0.9 m / 1.3 | Espuma de la orilla |
| Color / Ancho / Intensidad del borde | blanco / 0.35 m / 1.2 | Borde blanco en la silueta de objetos medio sumergidos |
| Altura / Tamaño / Velocidad de las ondas | 0.035 m / 0.08 / 0.22 | Ondas suaves (agua calmada) |
| Relieve de la superficie | 0.6 | Intensidad del relieve de la superficie |
| Color / Tamaño del reflejo, Destellos | blanco / 0.975 / 0.4 | Reflejo del sol y destellos |
| Color / Velocidad / Duración / Grosor de los anillos | celeste / 3.2 / 2.2 s / 0.35 | Anillos al entrar o salir del agua |

---

## 7. Inspector: PlayerController_Base

En **PlayerBase**.

**Controles**:
- **W/S**: avanzar o retroceder. **A/D**: girar.
- **Espacio**: propulsor (en el agua, subir o salir de un salto).
- **Shift izquierdo**: turbo (mantener). En el agua, al pulsarlo también hace el dash.
- **Ctrl izquierdo**: bucear (en el agua).
- **R**: cambiar de cámara: **primera persona → tercera persona → tercera persona mirando hacia atrás** → primera persona.
  Mirando hacia atrás, la cámara va delante del pez (`Reverse Camera Offset`, por defecto (0; 1,7; 5)) y mira lo que viene
  detrás: sirve para dispararle a las aves que te persiguen. Se dispara igual que siempre: la bala sale del pez hacia la
  mira y nunca choca con el propio pez (sus colisionadores se ignoran).
- **F**: lanzar los misiles teledirigidos (si tienes la mejora).
- **1 / 2** (o la rueda del ratón): cambiar entre la pistola y la metralleta de burbujas.
- **Clic izquierdo**: disparar. **Clic derecho**: disparo cargado. **Esc**: pausa.
- **Q**: esquive a la izquierda. **E**: esquive a la derecha.

**Esquive** (`PlayerController_Base.Dodge.cs`): un **impulso brusco de lado** (sin tener que girar) mientras el pez da
una **vuelta completa de 360°**. Sale de golpe a toda velocidad y frena enseguida: recorre 20 m en 0,5 s. Funciona
igual si vuela hacia adelante o hacia atrás, si sube, si cae o si nada: solo cambia el movimiento de lado (lo demás se
conserva). Durante 0,4 s las aves no lo pueden golpear. En el aire gasta 4 de combustible si tiene (sin combustible
igual esquiva); en el agua no gasta.
- **Tercera persona**: solo gira el modelo del pez; la cámara no gira (lo sigue de lado).
- **Primera persona**: la pantalla **no** da la vuelta (mareaba). La cámara solo se inclina 12° hacia el lado del
  esquive y vuelve. La vuelta completa se ve en el casco: un **arco de luz recorre el borde del visor** dando la
  vuelta entera hacia el lado del esquive y **8 líneas de velocidad** cruzan la pantalla (`HelmetVisorHUD`,
  `UpdateDodgeSpin`). El pez igual da la vuelta de 360° (se ve en tercera persona y en las pantallas de los demás).
- El **fuego del propulsor no gira** con el pez: sigue saliendo hacia donde salía.
Campos: `Dodge Left Key` Q, `Dodge Right Key` E, `Dodge On Double Tap` ✘ (si lo activas, también con doble toque de
A / D), `Double Tap Time` 0,28, `Dodge Distance` 20, `Dodge Duration` 0,5, `Dodge Cooldown` 0,6,
`Dodge Invulnerable` 0,4, `Dodge Energy Cost` 4.

### Movimiento
| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Walk Speed** | 5 | 6 | Velocidad máxima caminando. Con propulsor ×1.5 y en caída × `Air Control` |
| **Turn Speed** | 120 | 120 | Grados por segundo al girar fuera del agua |
| **Acceleration** | 8 | 8 | Fuerza con la que alcanza la velocidad |
| **Deceleration** | 6 | 6 | Frenado al soltar (en el suelo) y del giro |

### Vuelo
| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Fly Force** | 15 | 15 | Empuje hacia arriba del propulsor |
| **Max Fly Speed** | 8 | 8 | Velocidad máxima de subida |
| **Air Control** | 0.7 | 0.7 | Control al caer sin propulsor (multiplica la velocidad) |
| **Air Grip** | 3 | 3 | Qué tan rápido el rumbo en el aire sigue hacia dónde mira el pez: al girar con turbo traza la curva en vez de derrapar de lado |
| **High Speed Turn Factor** | 0.7 | 0.7 | Giro en el aire a velocidad máxima comparado con el normal (curvas más abiertas y estables) |
| **Air Turn Response** | 6 | 6 | Suavizado del giro en el aire (más bajo = más suave) |

El turbo en el aire empuja menos al acercarse a su velocidad máxima: llega a tope sin pasarse ni dar tirones.

**No atraviesa el terreno**: el Rigidbody usa detección continua. Además hay una red de seguridad: si entre un paso
de física y el siguiente el pez cruzó el suelo, un árbol o una roca, vuelve al punto del choque (por fuera) y pierde la
velocidad que lo metía adentro. Si de todos modos quedara debajo del terreno (fuera del lago), sube a la superficie.

### Referencias
| Campo | En escena | Qué hace |
|---|---|---|
| **Modelo Pez** | el modelo PESCAO | Modelo que se inclina al subir, caer y girar |
| **Camera Holder** | PlayerCamera | La cámara que maneja este script (**obligatorio**) |

### Cámara y efectos
| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Camera Tilt Amount** | 3 | 3 | Inclinación lateral de la cámara al girar (al nadar ×2.2) |
| **Camera Bob Speed** | 8 | 8 | Velocidad del balanceo al caminar |
| **Camera Bob Amount** | 0.05 | 0.05 | Altura del balanceo al caminar |

### Cámara en tercera persona
| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Is Third Person** | ✘ | ✘ | Empieza en tercera persona |
| **Toggle Camera Key** | C | Q | Tecla para cambiar de vista |
| **Third Person Offset** | (0, 1.7, -5) | igual | Posición de la cámara en tercera persona (relativa al jugador) |
| **First Person Offset** | (0, 1.7, 0) | igual | Posición de la cámara en primera persona (ojos). También es la altura de los ojos para saber si estás bajo el agua |

### Caída
| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Fall Multiplier** | 2.5 | 2.5 | Gravedad extra al caer (caída más pesada) |
| **Ground Check Distance** | 0.2 | 0.2 | Largo del rayo hacia abajo para saber si pisas suelo |
| **Ground Layer** | Nothing | Water | Capas que cuentan como suelo. La capa del terreno se agrega sola al empezar (sale un aviso en la consola si faltaba) |

### Efectos de pez
| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Tilt Speed** | 5 | 5 | Rapidez con la que el modelo se inclina |
| **Horizontal Tilt X** | 90 | 90 | Rotación X que deja al modelo acostado |
| **Max Rise Pitch** | 30 | 30 | Máxima inclinación de la nariz hacia arriba al subir |
| **Max Fall Pitch** | 22 | 22 | Máxima inclinación hacia abajo al caer |
| **Turn Bank** | 18 | 18 | Inclinación lateral al girar |

### Efectos bajo agua
| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Underwater Volume** | — | Global Volume (1) | Postproceso que se activa con los ojos bajo el agua |
| **Underwater Transition Speed** | 2 | 2 | Rapidez con la que se quita el efecto al sacar la cámara del agua. Al meterla es inmediato |

### Energía del Jetpack
| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Max Jetpack Energy** | 100 | 100 | Combustible máximo (también lo usa el turbo) |
| **Current Jetpack Energy** | — | 0 | Estado (no editar; empieza lleno) |
| **Jetpack Drain Rate** | 7 | 7 | Combustible por segundo con el propulsor encendido |
| **Jetpack Recharge Rate** | 35 | 35 | Recarga por segundo dentro del agua |
| **Jetpack Ignition Cost** | 3 | 3 | Coste extra al encenderlo (evita spamear Espacio) |
| **Jetpack Ignition Boost** | 3 | 3 | Impulso hacia arriba al encenderlo |
| **Jetpack Fall Brake** | 1.5 | 1.5 | Empuje extra si vienes cayendo (frena la caída) |
| **Jetpack Sputter Threshold** | 0.12 | 0.12 | Por debajo de este % el propulsor "tose" (empuje intermitente) |
| **Is In Water** | — | ✘ | Estado (no editar) |

### Turbo
| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Turbo Key** | Shift izq. | Shift izq. | Tecla del turbo (mantener) |
| **Turbo Air Speed** | 24 | 24 | Velocidad máxima con turbo fuera del agua |
| **Turbo Thrust** | 40 | 40 | Empuje hacia adelante del turbo |
| **Turbo Drain Rate** | 22 | 22 | Combustible extra por segundo con turbo (se suma al del propulsor) |
| **Turbo Swim Multiplier** | 1.7 | 1.7 | Multiplica la velocidad de nado con turbo |
| **Turbo Swim Drain Rate** | 10 | 10 | Combustible por segundo con turbo bajo el agua (y no recarga mientras lo usas) |
| **Turbo Fov Kick** | 14 | 14 | Grados que se abre el FOV con turbo |

### Física en agua
| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Water Surface Offset** | 0 | 0 | Ajuste fino de la altura de la superficie para el jugador |

### Nado
| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Swim Speed** | 11 | 11 | Velocidad de nado |
| **Swim Responsiveness** | 4 | 4 | Qué tan rápido alcanza esa velocidad |
| **Swim Glide** | 1.2 | 1.2 | Qué tan rápido frena al soltar (más bajo = planea más) |
| **Swim Turn Speed** | 170 | 170 | Grados por segundo al girar nadando |
| **Swim Eye Depth** | 0.7 | 0.7 | Profundidad a la que nada (cámara bajo la superficie) |
| **Dive Key** | Ctrl izq. | Ctrl izq. | Tecla para bucear |
| **Dive Depth** | 3 | 3 | Profundidad al bucear |
| **Buoyancy Spring** | 6 | 6 | Fuerza con la que se mantiene a la profundidad de nado |
| **Buoyancy Damping** | 3.5 | 3.5 | Amortiguación (evita que rebote arriba y abajo) |
| **Swim Rise Acceleration** | 22 | 22 | Aceleración hacia arriba con el propulsor bajo el agua |
| **Breach Boost** | 6 | 6 | Impulso extra al salir del agua con el propulsor (salto de delfín) |

### Impulso de nado (dash)
| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Swim Dash Key** | Shift izq. | Shift izq. | Tecla del dash (al pulsarla en el agua) |
| **Swim Dash Speed** | 22 | 22 | Velocidad del dash |
| **Swim Dash Duration** | 0.35 | 0.35 | Duración (s) |
| **Swim Dash Cooldown** | 1.1 | 1.1 | Espera entre dashes (s) |

### Cámara de nado
| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Swim Camera Sway** | 1.2 | 1.2 | Vaivén de la cámara al nadar |
| **Swim Fov Boost** | 10 | 10 | Grados que se abre el FOV a máxima velocidad de nado |
| **Dash Fov Kick** | 12 | 12 | Golpe de FOV al hacer el dash |
| **Water Contact Height** | 0.45 | 0.45 | Qué tan abajo del centro del jugador "toca" el agua (m) |

### Armadura
| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Max Armor** | 100 | 100 | Armadura máxima (vida). En 0 mueres |
| **Current Armor** | — | 0 | Estado (no editar; empieza llena) |
| **Min Damage** / **Max Damage** | 13 / 17 | 13 / 17 | Daño al chocar con objetos con `Enemy Tag` que no son pájaros con IA (los pájaros usan su propio `Damage`) |
| **Enemy Tag** | Enemy | Enemy | Tag de los enemigos |
| **Jetpack Water Effect** | — | partículas | Partículas del propulsor (SuitFX las usa si su propio *Jetpack Effect* está vacío) |

### Choques, fuera del agua y límite de la zona (`PlayerController_Base.Survival.cs`)
- **Choques**: chocar fuerte contra el suelo, un árbol o una roca quita armadura (más cuanto más fuerte) y rebota.
  Aviso en pantalla "¡CHOQUE! TRAJE −X%". Bajo el agua el golpe se amortiga. Si un ave te acaba de lanzar, la caída cuenta la mitad.
  Ejemplos con los valores de fábrica: caer de 5 m quita ~6 %, de 10 m ~20 %, de 20 m ~43 %; chocar con turbo contra un árbol ~24 %.
- **Varado**: en tierra, fuera del agua y sin carga para encender el propulsor. El casco cuenta los segundos;
  a los 4 s el pez empieza a asfixiarse y pierde armadura a golpes de un segundo, cada vez más rápido (de 3,5 a 9 % por segundo).
  Al volver al agua se acaba. Varado, caminar es muy lento.
- **Arrastrarse**: varado, cada pulsación de **ESPACIO** da un coletazo hacia adelante (hacia donde mira el pez). Hay que pulsar
  varias veces y girar con A/D para llegar al agua.
- **Límite de la zona**: a `Boundary Margin` metros de la orilla. Desde 30 m antes el casco avisa "LÍMITE DE LA ZONA"; al cruzarlo,
  el traje hace solo un giro en U (sube, da la vuelta con la nariz arriba y baja de nuevo hacia el lago) y te devuelve el control.

| Campo | Defecto | Qué hace |
|---|---|---|
| **Safe Impact Speed** / **Severe Impact Speed** / **Max Impact Damage** | 13 / 38 m/s / 0.6 | Desde qué velocidad de choque hace daño, con cuál quita el máximo y cuánto es ese máximo (fracción de la armadura) |
| **Stranded Grace** | 4 s | Segundos varado antes de asfixiarse |
| **Suffocation Rate** / **Rate Max** / **Ramp** | 3.5 / 9 / 8 s | Armadura por segundo al empezar, al final y en cuánto llega al final |
| **Stranded Walk Factor** | 0.35 | Velocidad al caminar varado |
| **Flop Forward** / **Flop Up** / **Flop Cooldown** | 4.5 / 4 / 0.28 s | Coletazo al arrastrarse |
| **Boundary Margin** / **Boundary Warn Band** | 170 m / 30 m | Distancia a la orilla del límite y del aviso |
| **U Turn Duration** / **U Turn Rise** | 1.3 s / 7 | Duración y altura del giro en U |

### Referencias UI y efectos de impacto
| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Ui Status** | — | UiManager | Barras del HUD (destello de daño) |
| **Ui Panel Rect** | — | panel del HUD | Panel que se sacude al recibir daño |
| **Shake Duration** | 0.2 | 0.5 | Duración de la sacudida de cámara al recibir daño (s) |
| **Shake Magnitude** | 0.3 | 20 | Intensidad de esa sacudida |
| **Is Dead** | — | ✘ | Estado (no editar) |

---

## 8. Inspector: PlayerShooting y SuitFX

### PlayerShooting (en PlayerBase)
La munición **no se recarga con el agua** (salvo que actives `Recharge Ammo In Water`): se recarga con las cápsulas del lago. No dispara durante la cinemática ni en pausa.

**Disparo recto y asistido:**
- La bala va **en línea recta** (sin gravedad) a 150 m/s, más la velocidad con la que avanzas.
- Se mueve **interpolada** (fluida entre pasos de física) y con detección continua desde el primer paso, así no atraviesa aves.
- La estela mide siempre lo mismo en metros (`Trail Length` de la bala, 14 m), vaya rápida o lenta.
- Apunta a lo que hay bajo la mira. Ignora lo que queda entre la cámara y el pez (en tercera persona eso torcía el disparo).
- **Ayuda de puntería**: si hay un ave a la vista a menos de `Aim Assist Angle` de la mira (más un margen por su tamaño), la
  bala va a donde **va a estar** el ave cuando llegue.
- Con un ave fijada, las marcas de la retícula se cierran en diagonal, se pone blanca y gira más rápido.
- Una bala que llega en menos de 0.1 s (de cerca) no da tiempo a que el ave la esquive.

**Metralleta de burbujas** (mejora del Taller): cada burbuja hace poco daño, así que tiene **su propio tanque de 240
burbujas** que se gasta antes que las balas. El tanque **se rellena solo dentro del agua** (30 burbujas por segundo) y
cada cápsula de munición también lo llena (8 burbujas por cada bala de la cápsula). Si el tanque se vacía, sigue
disparando con las balas del cargador: 8 burbujas por bala. Con la metralleta, el arco de munición del casco muestra el
tanque (marcas cada 40 burbujas).
Campos (no están en la escena, usan estos valores): `Bubble Shots Per Second` 10, `Bubble Damage Factor` 0.4,
`Bubble Capacity` 240, `Bubble Water Refill` 30, `Bubbles Per Pickup Ammo` 8, `Bubbles Per Ammo` 8.
Cada burbuja va **cargada de energía**: un halo cian que late, un núcleo blanco y una estela blanca y cian. Suena a
**metralleta** (sonido `Metralleta`, 4 variantes cortas), con un "pop" de burbuja suave encima.

**La mira se pone roja** cuando el arma elegida no puede disparar: con la pistola, sin balas; con la metralleta, sin
burbujas en el tanque y sin balas.

**Empuje de los disparos**: los disparos empujan un poco a las aves livianas (pistola 1,2, burbuja 0,3, cargado 5, en
`Projectile`), lo justo para que se note el golpe sin sacarlas del lago. Si igual se alejan, vuelven solas al pasar
30 m de la orilla (`Leash Margin` de las aves).

| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Shoot Key** | Mouse0 | Mouse0 | Disparo |
| **Projectile Prefab** | — | prefab de bala | La bala (`Projectile`) |
| **Shoot Force** | 150 | 150 | Velocidad de la bala en m/s (más alto = más recto y llega antes a donde apuntas) |
| **Fire Rate** | 0.3 | 0.2 | Segundos entre disparos |
| **Hold To Fire** | ✔ | ✔ | Mantener para ráfaga |
| **Fire Point** | — | punto del traje | De dónde sale la bala |
| **Player Camera** | — | PlayerCamera | Para apuntar con el ratón (rayo desde la cámara) |
| **Max Distance** | 500 | 500 | Alcance del rayo de puntería |
| **Aim Layers** | Everything | Everything | Capas contra las que apunta |
| **Base Spread** | 0.1 | 0.1 | Dispersión base (grados) |
| **Spread Per Shot** | 0.25 | 0.25 | Dispersión que suma cada disparo seguido |
| **Max Spread** | 1.2 | 1.2 | Dispersión máxima |
| **Spread Recovery** | 8 | 8 | Rapidez con la que vuelve a la precisión |
| **Air Spread** | 0.2 | 0.2 | Dispersión extra volando |
| **Inherit Forward Speed** | ✔ | ✔ | Suma a la bala la velocidad con la que avanzas: nunca se queda atrás ni parece que cae |
| **Aim Assist Angle** | 4 | 4 | Grados alrededor de la mira en los que el disparo busca un ave (0 = sin ayuda) |
| **Aim Assist Strength** | 0.9 | 0.9 | Cuánto corrige hacia esa ave (1 = justo a donde va a estar) |
| **Lead Targets** | ✔ | ✔ | Apunta adelante del ave según su velocidad, para que la bala llegue a donde VA a estar |
| **Locked Spread Factor** | 0.3 | 0.3 | La dispersión se multiplica por esto mientras la mira tiene un ave fijada |
| **Charge Key** | Mouse1 | Mouse1 | Disparo cargado (mantener y soltar) |
| **Charge Time** | 0.9 | 0.9 | Segundos para cargarlo |
| **Charged Ammo Cost** | 3 | 3 | Balas que gasta |
| **Charged Damage Multiplier** | 3 | 3 | Multiplica el daño |
| **Charged Scale** | 2.2 | 2.2 | Tamaño de la bala cargada |
| **Charged Speed Multiplier** | 1.25 | 1.25 | Velocidad de la bala cargada |
| **Muzzle Flash / Impact Effect / Charged Impact** | — | prefabs | Efectos de disparo e impacto (las salpicaduras en el agua las hace LakeWater) |
| **Fx Material Template** | — | material de partículas | Base de las partículas del disparo |
| **Shot Color** | celeste | celeste | Color de los efectos del disparo |
| **Recoil Kick** / **Charged Recoil Kick** | 1.2 / 4 | 1.2 / 4 | Retroceso de cámara normal y cargado |
| **Max Ammo** | 30 | 30 | Balas máximas (empieza lleno) |
| **Current Ammo** | — | 0 | Estado (no editar) |
| **Is In Water For Ammo** | — | ✘ | Estado (no editar) |
| **Recharge Ammo In Water** | ✘ | ✘ | Si lo activas, el agua también recarga balas |
| **Ammo Recharge Interval** | 0.2 | 0.2 | Segundos por bala al recargar en el agua |

### SuitFX (en PlayerBase)
Efectos del traje: burbujas al nadar, partículas de velocidad bajo el agua, dash, y luz, chispas, ignición y "tos" del propulsor.

| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Fx Material Template** | — | material de partículas | Base de todas las partículas del traje |
| **Bubble Color** | celeste | celeste | Color de las burbujas |
| **Bubbles Idle** / **Bubbles At Full Speed** | 3 / 45 | 3 / 45 | Burbujas por segundo quieto y a máxima velocidad |
| **Bubble Offset** | (0, 0, -0.7) | igual | De dónde salen las burbujas (relativo al jugador) |
| **Dash Burst Prefab** | — | prefab | Efecto del dash |
| **Speed Motes** | ✔ | ✔ | Partículas que flotan en el agua y se estiran al ir rápido |
| **Jetpack Effect** | — | partículas | Llama del propulsor |
| **Jet Color** | celeste | celeste | Color del propulsor |
| **Jet Light Intensity** | 4 | 4 | Intensidad de la luz del propulsor |
| **Jet Ignite Prefab** | — | prefab | Efecto al encender el propulsor |

---

## 9. Inspector: interfaz

### UI_PlayerStatus (en UiManager): barras de jetpack, munición y armadura
Las barras y el contador viejos se ocultan solos: ahora el propulsor, el traje y la munición se ven en el visor del casco
(`VisorStatusHUD` y `VisorAmmoHUD`). Para volver a los viejos activa **Use Old Bars** / **Use Old Ammo Counter**.
Las grietas y el filtro rojo de daño siguen saliendo de aquí.

| Campo | En escena | Qué hace |
|---|---|---|
| **Player Controller** / **Player Shooting** | PlayerBase | De dónde lee energía, armadura y balas |
| **Ui Panel** | panel del HUD | Panel principal |
| **Jetpack Slider / Text / Icon / Back Ground / Slider Image** | elementos UI | Barra de combustible |
| **Ammo Text / Ammo Icon** | elementos UI | Contador de balas |
| **Ammo Empty Color** | rojo | Color al quedarte sin balas |
| **Blink Speed** | 2.5 | Velocidad del parpadeo de aviso |
| **Low Ammo Threshold** | 5 | Parpadea con estas balas o menos |
| **Low Energy Threshold** | 25 | Parpadea con este % de combustible o menos |
| **Armor Slider / Fill Image / Icon / Text** | elementos UI | Barra de armadura |
| **Crack Overlay** | imagen | Grieta vieja (imagen fija). Ya no se usa: ahora el cristal del casco se agrieta solo (HelmetVisorHUD) |
| **Use Old Crack** | ✘ | Vuelve a mostrar la grieta vieja con poca armadura |
| **Red Filter** | imagen | Filtro rojo al recibir daño o morir |
| **Armor Low Color** | rojo | Color con poca armadura |
| **Armor Low Threshold** | 25 | Armadura baja por debajo de este valor |
| **Red Filter Intensity** | 0.3 | Intensidad del filtro rojo |
| **Low Blink Time** | 2.5 | Con poca armadura el filtro rojo parpadea estos segundos y después queda fijo |
| **Low Steady Factor** | 0.35 | Intensidad del rojo fijo (fracción de Red Filter Intensity): avisa sin molestar |
| **Ui Panel Rect** | panel del HUD | Panel que se sacude |
| **Ui Shake Duration** / **Ui Shake Magnitude** | 0.5 / 18.5 | Sacudida del panel al recibir daño |

### HelmetVisorHUD (en VistaInterior): vista desde el casco
Construye el marco, el cristal, la retícula y los textos por código. **Durante la cinemática se apaga entero.**

**Grietas del cristal**: el cristal del casco se raja de a poco. Sale una grieta en forma de telaraña cada vez que el
traje baja del 60%, 40%, 25% y 12%. Cada grieta aparece con un destello, un crujido y una sacudida, y crece desde el
punto del golpe. Se borran si el traje se repara un poco más allá de ese umbral. Bajo el agua se notan menos.
Las grietas se dibujan por código (brazos rectos con quiebres, ramas y anillos), cuatro distintas.

**Poca vida**: el borde del visor, la barra del traje y el filtro rojo de pantalla parpadean unos segundos al bajar del
25% (y otra vez al bajar del 12%). Después quedan en un rojo fijo y suave.

| Campo | Defecto | Qué hace |
|---|---|---|
| **Crack Opacity** / **Crack Color** | 0.9 / blanco azulado | Opacidad y color de las grietas |
| **Low Health Blink Time** | 2.5 | Segundos que parpadea el rojo de poca vida (borde y barra del traje) |
| **Low Health Steady Red** | 0.35 | Qué tan rojo queda el borde después de parpadear |

**Verlo en el editor sin darle Play**: menú **Herramientas > Casco > Vista previa del casco**.
- Abre una ventana y arma el casco como en el juego: marco, cristal, munición, propulsor, traje, misión, retícula y textos.
- Se mira en la ventana **Game** (la abre sola).
- En la ventana eliges los valores de ejemplo: traje, propulsor, munición, en el agua, cámara bajo el agua, tercera persona,
  peces, oleada, depredadores y cuenta atrás.
- Los botones **Encendido / Golpe / Gotas / Mancha** prueban los efectos.
- **Para ajustarlo**: cambia los valores de este HelmetVisorHUD en el Inspector (colores, tamaño del visor, opacidades,
  retícula...). La vista previa se regenera sola al instante.
- Es una **copia** ("Casco (vista previa · no se guarda)") con un jugador de ejemplo invisible. **No se guarda en la escena**:
  se quita sola antes de guardar, al darle Play, al recompilar y al cerrar la escena, y vuelve después.
- Tu canvas y el panel viejo del HUD (`Hud Panel`) no se tocan: se ven y se editan como siempre.
- Si tocas la copia directamente, esos cambios se pierden al regenerar.
- Los misiles, el escudo y el sonar solo salen en Play (dependen de las mejoras).
- **Herramientas > Casco > Quitar vista previa** (o el botón **Quitar**) la borra.
**El casco solo se ve en primera persona**: marco, munición (`VisorAmmoHUD`), propulsor y traje (`VisorStatusHUD`), misión (`VisorMissionHUD`), textos y sonar.
En tercera persona queda solo la retícula (el panel de misión, como todo el casco, es solo de primera persona).
**Panel de misión (`VisorMissionHUD`, borde izquierdo del visor, el espejo de la munición):**
- Arco de celdas: una por pez. Las encendidas son los peces a salvo y se apagan de arriba hacia abajo cuando cazan uno.
- La **marca roja** del arco es el límite: si las celdas encendidas llegan ahí, pierdes el nivel.
- Número grande de peces a salvo con "/ total". Cerca del límite se pone en rojo, parpadea y dice ¡CARDUMEN EN PELIGRO!
- OLEADA 2 / 3 con un rombo por oleada, los depredadores vivos (o ZONA DESPEJADA) y la cuenta atrás de la próxima oleada. Si una gaviota te acierta en primera persona, el cristal se ensucia unos segundos.
**Paleta azul eléctrico con destellos:**
- El borde del visor respira.
- Cada 4.6 s dos destellos recorren el marco: uno por arriba de izquierda a derecha y otro por abajo de derecha a izquierda.
- En las celdas de munición y en las barras de propulsor y traje pasa un brillo casi blanco cada pocos segundos (no pasa si la barra está en rojo).

| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Player** / **Shooting** | — | PlayerBase | De dónde lee el estado |
| **Hud Panel** | — | panel del HUD | Panel que se mueve con la inercia del casco |
| **Accent / Frame Color / Danger Color / Water Tint** | azul eléctrico (0.25, 0.72, 1) / azul marino casi negro / rojo / verde agua | igual | Colores del casco |
| **Frame Opacity** | 0.92 | 0.92 | Opacidad del marco |
| **Rim Glow** | 0.65 | 0.65 | Brillo del borde del visor |
| **Visor Size** | 0.97 | 0.97 | Qué tanto invade el marco (más alto = casco más cerrado) |
| **Scanline Opacity** | 0.05 | 0.05 | Líneas de escaneo del cristal |
| **Reflection Opacity** | 0.07 | 0.07 | Reflejo del cristal |
| **Underwater Tint Opacity** | 0.45 | 0.45 | Tinte del cristal bajo el agua |
| **Droplets On Exit** | 14 | 14 | Gotas en el cristal al salir del agua |
| **Sway From Turn / Sway From Vertical / Max Sway / Sway Smoothing** | 0.12 / 1.8 / 28 / 6 | igual | Inercia del HUD al girar o subir |
| **Breathing Amount** | 2 | 2 | "Respiración" del HUD |
| **Show Reticle** | ✔ | ✔ | Muestra la retícula |
| **Reticle Follows Mouse** | ✔ | ✔ | La retícula sigue al ratón |
| **Hide System Cursor** | ✔ | ✔ | Oculta el cursor del sistema |
| **Reticle Size** | 34 | 34 | Tamaño de la retícula |
| **Show Status Text** / **Show Readout** | ✔ / ✔ | ✔ / ✔ | Textos de estado y lectura del traje |
| **Boot Duration** | 1.4 | 1.4 | Duración de la animación de encendido del casco |

### PauseMenu (en UiManager)
Construye por código la pausa, la pantalla de "TRAJE DESTRUIDO" y la de resultado (ver [Menú, mapa de niveles, cómics y progreso](#menú-mapa-de-niveles-cómics-y-progreso)). Los nombres de las escenas están en `GameSession` (`MainMenu` y `SampleScene`). En la pausa, a la derecha, la ficha **SONIDO** con los volúmenes (general, música y efectos; ver [Sonido](#sonido-assetsscritpsaudio)).

| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Player** | — | PlayerBase | Para detectar la muerte |
| **Pause Key** | Escape | Escape | Tecla de pausa |
| **Death Screen Delay** | 1.5 | 1.5 | Segundos antes de mostrar "TRAJE DESTRUIDO" |

### GameHUD (se agrega solo al GameDirector al darle Play)
Muestra los mensajes, la barra del jefe, las flechas a pájaros y cápsulas, y las barras de cine. Sus objetivos de abajo a la derecha (oleada, depredadores, peces) solo aparecen si no hay casco: con el casco van dentro del visor (`VisorMissionHUD`). Solo se edita en Play o agregándolo a mano al GameDirector:
| Campo | Defecto | Qué hace |
|---|---|---|
| **Pickup Marker Range** | 70 | Distancia a la que marca las cápsulas en pantalla |
| **Low Ammo For Arrow** | 8 | Con estas balas o menos, muestra la flecha a la cápsula más cercana |

### MainMenu (escena MainMenu)
Construye todo por código: las pantallas Título, Modos, Mapa, Controles (`MainMenu.Controls.cs`), Cooperativo y Archivo de aves, y el fondo. Los niveles los lee de `Resources/LevelCatalog`; los bocetos del Archivo, de `Resources/Archivo`; el **título**, de `Resources/UI/Logo.png` (solo el texto FISH OUT / OF WATER, sin el pez; si falta, escribe el título con `Title Line 1` y `Title Line 2`).

**Logo** (`Herramientas/Logo`): el protagonista es un **render 3D del modelo del juego** (`PESCAO.fbx` con sus
texturas, la luz del pecho encendida y la luz azul marino del menú) que sale volando de una salpicadura de agua con el
fuego del propulsor, junto al título **FISH OUT** (naranja) / **OF WATER** (azul) con la fuente del menú (Oxanium),
relieve azul marino y borde de luz azul. Dos pasos:
1. `render_pez_3d.py` (Blender como módulo, `pip install bpy`; Cycles en CPU) hace los renders con fondo transparente en
   `Herramientas/Logo/renders/` (el del logo, el del ícono y una toma de solo lo que brilla, para el resplandor). Solo
   hace falta si cambia el modelo o la pose. `python Herramientas/Logo/render_pez_3d.py` (desde la raíz del proyecto)
2. `logo.py` (numpy y Pillow) les pone el resplandor y el halo azul y compone:
   - `Assets/Resources/UI/Logo.png`: **el título del menú, solo el texto** (sin el pez), fondo transparente, con las
     líneas de escaneo de los hologramas y las esquinas de marco de los paneles de la interfaz. También sale al
     principio de los créditos.
   - `Assets/Resources/UI/Icono.png` (1024 × 1024, el pez 3D de frente sobre azul marino): el **ícono de la
     aplicación**, en Project Settings > Player > Default Icon.
   - `Itch/logo.png`: el logo completo con el pez 3D y el título, para la página de itch.io.
   `python3 Herramientas/Logo/logo.py`

| Campo | Defecto | En escena | Qué hace |
|---|---|---|---|
| **Workshop Backdrop** | ✔ | ✔ | El Taller de fondo, con la cinemática del traje en el título. Apagado (o sin la escena `Taller` en Build Profiles): el fondo simple de antes |
| **Hero Model** | — | PESCAO.fbx | Solo con el fondo simple: modelo que flota junto al título (vacío = sin modelo) |
| **Hero Animator** | — | Fish.controller | Solo con el fondo simple: animación del modelo |
| **Hero Height** | 3.2 | 3.2 | Solo con el fondo simple: tamaño del modelo en pantalla |
| **Title Line 1** / **Title Line 2** | FISH OUT / OF WATER | igual | Las dos líneas del título |
| **Subtitle** | UN PEZ. UN TRAJE. NADA DE AGUA. | igual | Texto bajo el título |

Estilo: el mismo del visor del casco (holograma azul eléctrico con destellos casi blancos y detalles naranja). Fuentes **Oxanium** (títulos) y **Rajdhani** (textos), en `Resources/Fonts` (licencia OFL en `LICENCIAS.txt`). Todo eso está en `MenuUI`, que también usan la pausa, el resultado, el Taller y el visor de cómics.

#### Fondo del menú: el Taller y la cinemática del traje
`MainMenu` carga la escena **Taller** junto al menú (sin quitar el menú) y le avisa que es de fondo (`WorkshopFlow.RequestMenuBackdrop`). El Taller arma su cueva y su guarida como siempre, pero sin la interfaz ni la visita, y agrega **`MenuBackdrop`** (`Assets/Scritps/UI/MenuBackdrop.cs`), que hace todo lo demás. La cámara del menú se apaga y se usa la del Taller.

- **Pantalla de título**: una cinemática de unos 37 segundos que se repite:
  1. **La guarida**: la cámara baja entre los rayos de luz, con la sala de armaduras al fondo.
  2. **El mecánico**: primer plano del bagre mientras el brazo robótico suelda en el soporte.
  3. **Llega el pez**, sin traje, nadando hasta el soporte (la cámara lo sigue).
  4. **El traje**: las piezas aparecen girando a su alrededor y se le encajan una a una, de los pies a la escafandra, con chispas, destello y golpe de metal; la cámara da la vuelta. Al final, un anillo de luz sube por el traje.
  5. **El traje puesto**: plano medio del pez con el traje (de la cintura a la escafandra; antes era un primer plano muy pegado); un destello cruza el visor.
  6. **Despegue**: se agacha, enciende el propulsor (llama y burbujas), sube y se mete por **la salida de la cueva**: un hueco redondo en el centro del techo con un túnel de roca que sube hasta la superficie del lago (brilla arriba; por ahí entran la luz y los rayos y suben burbujas). Una cámara desde abajo lo ve alejarse por el túnel hacia la luz.
  7. **Afuera, en el lago donde se pelea**: un destello, rompe el agua (salpicadura y ola) y vuela hacia la bandada de aves que da vueltas sobre la orilla. El lago se ve como el del juego: su cielo (`Resources/Ambiente/Cielo_Lago`), y orillas con juncos, nenúfares, pradera y bosque con los mismos modelos de la decoración del lago (`Resources/Decoracion/Decoracion_Lago`). Las aves son las del juego (las que no son jefes, sacadas del catálogo de niveles).
- **Las demás pantallas** (modos, mapa, controles, cooperativo, archivo): la guarida tranquila, con el pez ya con su traje en el soporte y la cámara moviéndose despacio; el fondo se oscurece un poco para que se lean los paneles.
- En el título, una sombra a la izquierda deja leer el título y los botones; la cinemática encuadra lo importante a la derecha.
- Las piezas del traje: todo lo que en el modelo del traje (`Suit Model` del Taller) no es el pez (cabeza, ojos, cuerpo y aletas). Para que vuelen, se copia cada pieza en la pose de ese momento; al terminar vuelven las de verdad (animadas). Si el modelo trae el traje en una sola malla, llega como una sola pieza.
- Si la escena `Taller` no está en **File > Build Profiles**, o no se puede armar, el menú usa el fondo simple de antes (y la consola lo avisa).

### ComicViewer (se crea solo)
No tiene campos: lo abren el mapa (cómic de antes) y el resultado (cómic de después). Los cómics se editan en `Data/Comics` (ver [Campos de un Cómic](#archivos-de-datos-niveles-aves-peces-y-cómics)).

---

## 10. Componentes creados por código

Estos componentes aparecen al darle Play. **Lo que cambies en su Inspector durante el juego se pierde.** Para ajustarlos de forma permanente:
- Cambia el archivo **Pez** o **Ave** en `Assets/Data` (lo marcado como "por tipo").
- O cambia el valor por defecto en el script.

### FishAI (cada pez)
| Campo | Defecto | Qué hace |
|---|---|---|
| Wander Speed / Flee Speed | 3.2 / 9.5 | Velocidad nadando tranquilo y huyendo (**× Speed Multiplier del tipo**) |
| Acceleration / Turn Speed | 6 / 5 | Respuesta al cambiar de velocidad y de dirección |
| Cruise Depth | (0.5, 1.6) | Profundidad normal bajo la superficie |
| Bottom Clearance | 0.6 | Distancia mínima al fondo |
| Threat Radius | 22 | A qué distancia detecta a un pájaro (×1.5 si lo está cazando) |
| Panic Depth | (3.5, 6) | Profundidad a la que intenta escapar |
| Panic Stamina | 6 | Segundos que aguanta escondido (**× Stamina Multiplier del tipo**) |
| Exhausted Time / Stamina Recovery | 4 / 0.8 | Tiempo agotado y velocidad de recuperación |
| Alarm Radius | 14 | Al ser atrapado, asusta a los peces en este radio |
| School Id / School Radius / Separation Radius | auto / 14 / 2.2 | Cardumen asignado, tamaño del cardumen y distancia entre peces |
| Suffocate Time | 6 | Segundos fuera del agua antes de morir |
| Visual / Procedural Wiggle / Wiggle Amount | auto / **por tipo** | Modelo y coleteo |

### Peces defensores (`DefenderFish`, desde el nivel 10)
Desde el nivel 10 se suman **2 peces defensores cada 3 niveles**: 2 en los niveles 10-12, 4 en 13-15, 6 en 16-18 y 8 en 19-20.
En el **cooperativo en línea no hay defensores** (`DefenderCount` devuelve 0 con `IsCoop`): solo los jugadores.
Son peces de otros colores (verde, violeta y turquesa, no naranja como el protagonista) con un **traje gris y blanco**
(`Traje_Defensor`): casco con visor, mochila con tanques y un cañón de agua en la espalda.
- **No vuelan**: nadan rápido (8,5 m/s; los demás pasean a ~3 m/s) cerca de la superficie, sin hundirse mucho, cada uno
  por su **sector** del lago. Si un ave caza a un pez cerca, van hacia ese pez a defenderlo.
- **Disparan** a las aves que los siguen o que cazan peces cerca (apuntan adelante del ave).
- **Si los atrapan, se sueltan al instante**: la descarga del traje hace que el ave lo suelte, salga despedida y quede
  aturdida un momento (buen momento para dispararle). Cada vez el traje pierde un tercio.
- Al tercer atrapón **el traje se rompe** ("¡UN DEFENSOR PERDIÓ SU TRAJE!") y queda como un pez normal: huye y se lo
  pueden comer como a los demás.
- Cuentan como peces a salvo (están en el total de la misión).

En el GameDirector (**Peces defensores**): `Defender Start Level` (10), `Defender Level Step` (3), `Defenders Per Step`
(2), **`Test Defenders`** (para probarlos en cualquier nivel: pon por ejemplo 2), `Defender Suit Model` (Traje_Defensor) y
`Defender Materials` (PezVerde, PezVioleta, PezTurquesa en `Assets/Models/PezNormal`).
**Armas**: la mitad lleva **pistola** (12 de daño por disparo, uno cada 0,8 s) y la otra mitad la **metralleta de
burbujas** (ráfagas de 8 burbujas de energía de 2 de daño, 10 por segundo, y una pausa de 0,6 s).

**Las aves responden**: el ave a la que le dispara un defensor (solo esa) a veces (60%) deja al jugador y a su presa y
se lanza a atrapar al defensor (al atraparlo, la descarga la suelta y el traje pierde vida). Si recibe muchos disparos
seguidos (3 de pistola o una ráfaga de burbujas), se aleja de ese defensor un par de segundos.

**En el casco** (solo en primera persona): el panel de misión muestra **DEFENSORES 3 / 4** (los que siguen con traje),
que destella en rojo cuando cae uno, y sale la alerta **DEFENSOR DESTRUIDO // QUEDAN 3**.
En el componente `DefenderFish` de cada uno (se agrega solo): `Suit Health` 100, `Damage Per Catch` 34,
`Patrol Speed` 8,5, `Patrol Depth` (0,35-0,7), `Escort Range` 20, `Weapon` (Pistol / Bubbles), `Range` 26,
`Fire Interval` 0,8, `Damage` 12, `Shot Speed` 90, `Bubble Damage` 2, `Bubble Rate` 10, `Bubble Burst` 8,
`Bubble Pause` 0,6, `Bubble Speed` 110.

### BirdAI (cada pájaro)
| Campo | Defecto | Qué hace |
|---|---|---|
| Arrival / Patrol / Chase / Dive / Carry Speed | 24 / 12 / 18 / 28 / 9 | Velocidades (**× Speed Multiplier del tipo**) |
| Acceleration / Turn Speed | 26 / 5.5 | Respuesta del vuelo |
| Patrol Altitude | (12, 20) | Altura de patrulla sobre el agua |
| Stalk Altitude | 9 | Altura al acechar un pez |
| Min Altitude Above Ground | 3 | Altura mínima sobre el terreno |
| Max Altitude | 55 | Techo sobre el agua (persiguiendo al jugador puede subir hasta 25 m por encima de él) |
| Leash Margin | 15 | Metros más allá de la orilla desde los que vuelve al lago |
| Wall Margin | 28 | **Muro**: por más que la empujen los disparos, no pasa de aquí y vuelve enseguida |

Si un ave persigue al jugador fuera del lago, el muro y la vuelta se corren hasta un poco detrás de él.

**Flanqueo**: si un ave viene de frente al jugador y ya está cerca (6 a 16 m), a veces no sigue recto: se abre hacia un
costado y lo golpea desde el lado, así hay que girar para seguirla con la mira. Lo hacen las aves de embestida y de
picada (no los jefes), más seguido las más ágiles (hasta 1 de cada 2 pasadas).

Las aves ya no se van al cielo ni se atascan en los bordes: al chocar con un árbol o una ladera la rodean por un lado (no
suben sin parar); y si quieren volar pero casi no avanzan durante 3 s, o se alejan demasiado, salen un momento volando
hacia el centro del lago a una altura segura.
| Hunt Range | 75 | Distancia máxima a la que elige presa |
| Stalk Time | (1, 2) | Segundos acechando antes de lanzarse |
| Max Dive Distance | 22 | Distancia máxima para lanzarse en picada |
| Catch Radius / Catch Depth | 2.4 / 2 | Alcance y profundidad máxima para atrapar |
| Carry Time | **por tipo** (3.5) | Segundos hasta comerse el pez (tiempo para rescatarlo) |
| Dive Cooldown | (1.8, 3.2) | Espera entre picadas |
| Detect Range | **por tipo** (26) × 1.25 | Distancia a la que te ve |
| Lose Range | 80 | Si te alejas más, pierde el interés |
| Aggro Memory | 10 | Segundos que te persigue después de que le dispares |
| Attack Reach | 2.6 | Distancia para embestirte |
| Damage | **por tipo** (15) | Armadura que te quita |
| Knockback Force / Knockback Up | 16 / 6 | Empujón horizontal y vertical |
| Stun Duration | 0.7 | Segundos quieto tras embestirte, después de rebotar hacia atrás (las embestidas rápidas usan solo una parte) |
| Player Hidden Depth | 1.5 | Más hondo que esto bajo el agua, no te ve |
| Visual / Procedural Flap / Wing y Talon Bone Names / Catch Point Offset | **por tipo** | Modelo, aleteo y garras |
| Flap Speed / Flap Angle | 7 / 28 | Aleteo por código |
| Hit / Death Prefab | del GameDirector | Efectos |

#### Cómo pelea cada ave (`BirdAI.Combat.cs`)
Además de su forma de pescar, cada especie te ataca a su manera:

| Ave | Ataque | ¿La empujan tus disparos? |
|---|---|---|
| Gaviota | **Hostigadora**: rota entre una pasada de bombardeo, "regalos" lanzados en arco desde lejos y una picada en zigzag (los regalos ensucian el visor) | Sí |
| Martín pescador | **Rayo**: se detiene, te apunta y cruza en línea recta a velocidad altísima | Mucho (es liviano) |
| Charrán | **Enjambre**: embestidas rápidas; los de alrededor lo siguen uno tras otro | Mucho |
| Garza | **Estocada** larga y fuerte después de levantar el pico | No (blindada) |
| Cormorán | **Torpedo**: embestidas rectas, también bajo el agua | Poco |
| Serreta | **A distancia**: te rodea de lejos y escupe chorros de agua en ráfagas | Sí |
| Pelícano | **Aplastador**: embestida pesada que empuja mucho | No (blindado) |
| Águila pescadora | **Picada** desde muy alto | Poco |
| Piquero | **Kamikaze** (`BirdAI.Kamikaze.cs`): **no caza peces**. Te rodea a 16 m, un poco más alto; se queda quieto, chilla y se pone rojo (aviso de 0,55 s: ¡dash!) y se lanza en línea recta, muy rápido, corrigiendo poco. Si te alcanza te quita 16 y revienta; si lo esquivas pasa de largo, remonta y vuelve a intentarlo. Si nadas hondo (más de 2 m) espera arriba | Mucho (frágil: 1 o 2 disparos) |

Los proyectiles de las aves (`EnemyProjectile`) los absorbe el Escudo de burbuja como cualquier golpe.

**Más agresivas:**
- Cuando un ave empieza a pelear contigo o recibe un disparo, **avisa a la bandada**: hasta 3 aves a menos de 30 m se suman al ataque (cada una avisa como mucho cada 4 s).
- Cada especie tiene además un segundo ataque:
  - Martín pescador: a veces rebota y repite el rayo.
  - Garza: a veces encadena una segunda estocada.
  - Serreta: alterna ráfagas de 3 con abanicos de 3 chorros.
  - Gaviota: nunca repite la táctica anterior (pasada, desde lejos o picada en zigzag).
  - Águila pescadora: si te alcanza, te lanza por los aires.
  - Pelícano: si estás lejos, te lanza bolas de agua en arco.

**Pelean como naves (`BirdAI.Evasion.cs`):**
- **Esquivan tus disparos.** Si la bala va hacia ellas, reaccionan con un tonel (giro completo) y se apartan de la línea de fuego. Tienen recarga: con fuego seguido terminas acertando.
- **Zigzag.** Si las sigues con la mira un rato, empiezan a zigzaguear. Las embestidas llegan zigzagueando, pero el zigzag se cierra al final para que el golpe conecte.
- **Viraje.** Después de atacar se van hacia un costado (no siempre hacia arriba). Ahí es cuando menos se mueven.
- **Huida.** Con poca vida (30 %), muchas escapan unos segundos al borde del lago soltando plumas y vuelven furiosas.
- Cada especie tiene su **agilidad**: martín pescador y charrán esquivan mucho; garza y pelícano (blindados) casi nada.

| Ave | Esquiva (prob. por disparo que le iba a dar) | Huye herida |
|---|---|---|
| Martín pescador | 59 % | 80 % |
| Charrán | 55 % | 60 % |
| Gaviota | 44 % | 70 % |
| Serreta | 42 % | 60 % |
| Águila pescadora | 38 % | 45 % |
| Cormorán | 34 % | 50 % |
| Garza | 17 % | 20 % |
| Pelícano | 13 % | 25 % |

**Tamaño y vida:** las aves comunes son 1.35 veces más grandes (modelo y esfera de impacto) y tienen 1.5 veces más vida
(gaviota 45, martín pescador 30, charrán 25, serreta 50, cormorán 90, garza 135, águila pescadora 165, pelícano 210).
El piquero tiene 30 a propósito (1 o 2 disparos), pero es el más veloz en la embestida.

#### Efecto al dispararles (`Assets/Scritps/FX/HitFX.cs`)
Se crea solo y no tiene campos. Las armas del traje son de agua: cada impacto revienta como un **globo de agua**.
- **Todo el ave se pone roja** (rojo coral, como el naranja del pez) con cada golpe: se tiñe el color del material y se enciende la emisión, así se ve también a la sombra y de lejos. Un destello fuerte y dos o tres encendidos cortos que se apagan. Azul si es blindada (garza, pelícano) y dorado si es un jefe vulnerable. Además un pequeño **bamboleo**.
- **Con poca vida** (menos del 35 %) las aves comunes **laten en rojo**, más rápido cuanto menos vida les queda: sabes cuál está por caer.
- **Al morir** el ave se pone **roja incandescente** un instante y después se apaga a un gris oscuro mientras cae.
- Todo con un solo `MaterialPropertyBlock` por ave (sin materiales nuevos ni shaders extra).
- **Gotas** que salen disparadas y caen (se estiran con la velocidad), una **nube de rocío**, **plumas** del color de la especie, un **aro** y un **fogonazo**. Los golpes fuertes (disparo cargado, misil) llevan el doble de agua, **chispas** y un pequeño sacudón de cámara.
- **Número de daño** que sube y se desvanece (los impactos seguidos se suman). En un jefe vulnerable sale con "x2".
- Al primer impacto en un ave blindada sale "BLINDADA".
- **Ave derribada: explosión de agua** (unas 60 gotas, rocío, plumas, chispas y dos ondas), un **sacudón de cámara** si estás a menos de 35 m y una **pausa cortísima** (hit-stop de 0,05 s) si fue cerca: el golpe se siente. Los jefes: el doble de agua y un sacudón más fuerte (sin pausa: tienen su cámara lenta).
  - La pausa nunca pasa en cooperativo, en la pausa del juego, cargando ni durante la cámara lenta del final.
- **Sonidos**: el golpe suena como agua que revienta (`GolpeAgua`, con el golpe sordo del ave más bajito) y el derribo como una explosión de agua (`ExplosionAgua`, con el grito del ave más bajito). Más graves cuanto más grande es el ave.
- **Rendimiento**: todo sale de 5 sistemas de partículas que se crean una sola vez (no se instancia nada por golpe). Cuanto más lejos de la cámara, menos partículas (nada a más de 140 m; detrás de la cámara, casi nada), y hay un **tope de 240 partículas nuevas por cuadro**, así una ráfaga larga de la metralleta no dispara miles de golpe.

#### Jefes (`BirdAI.Boss.cs` y `BirdAI.BossFlow.cs`)
Los jefes son más grandes y **no cazan como las demás aves**: pelean siempre cerca del jugador y cada pocos segundos
hacen un **ataque fuerte** (después quedan agotados y vulnerables). Sus ataques son una amenaza para todo el cardumen:

| Jefe | Ataques fuertes |
|---|---|
| Garza Gris Gigante | Estocada (la ola aturde peces; desde la fase 2 **ensarta** 1 o 2 peces aturdidos) · Pisotón en el agua (lanza peces fuera, a la orilla) · Lluvia de dardos (fase 2+) · **Barrida** |
| Pelícano Saco Sin Fondo | Remolino (arrastra peces y se traga el centro) · Cañonazo de agua (explota y aturde peces) · Bocado (fase 2+) · **Barrida** (hasta 6 peces) |
| Cormorán Rey | Torpedos (2 a 4 seguidos, arriba y abajo del agua) · Onda expansiva submarina (aturde y se lleva peces) · **Barrida** buceando |
| Reina Águila Marina | Picadas (1 a 3) · Ráfaga de plumas · Vendaval (te empuja y saca peces del agua; fase 2+) · **Barrida** |

**Movimiento fluido** (antes se notaban "mecánicos": giraban a distancia fija, frenaban en seco y repetían el orden):
- **Pasadas como un caza** entre ataques fuertes: apuntan a un costado del jugador, cierran la curva y lo golpean al pasar,
  siguen de largo con la inercia, viran en una curva amplia y vuelven por otro lado. El giro tiene un tope (grados por
  segundo), así que nunca cambian de dirección de golpe. En el viraje lanzan su ataque a distancia (dardos de la garza,
  escupitajos del pelícano, plumas de la reina). El cormorán hace las pasadas también bajo el agua.

  | Jefe | Velocidad de la pasada | Giro | Radio del viraje |
  |---|---|---|---|
  | Garza Gris | 1,75 × persecución | 150°/s | 12 m |
  | Pelícano | 1,35 × | 85°/s | 16 m |
  | Cormorán Rey | 1,8 × | 130°/s | 10 m |
  | Reina Águila | 1,6 × | 110°/s | 18 m |

  En cada fase van un 13 % más rápido y giran más.
- **Las cargas no se frenan en seco**: la garza se encabrita deslizándose de lado antes de la estocada; el cormorán se
  echa hacia atrás antes de cada torpedo; la lluvia de plumas y el cañonazo los lanzan dando vueltas a tu alrededor.
- **Barrida sobre el cardumen** (todos): avisa ("¡... VA POR EL CARDUMEN!"), toma carrera en curva, el cardumen se
  paraliza del susto y pasa rasante (el cormorán, buceando) dejando una estela de espuma. Se lleva **varios peces de una
  pasada**: 2 en la fase 1, 3 en la 2 y 4 en la 3 (el pelícano, 4, 5 y 6).
- **Elige el ataque según la situación** (ya no en orden fijo): si estás lejos (más de 40 m) o escondido en lo hondo, o
  si hay un cardumen apretado, va por los peces. Nunca repite el mismo ataque seguido.
- **Combos**: en la fase 2 a veces (50 %) y en la fase 3 siempre encadena 2 (o 3) ataques fuertes sin la pausa
  vulnerable entre ellos. Si se llevó peces, el combo termina.
- Esperan menos entre ataques fuertes: 3,2 s en la fase 1, 2,4 s en la 2 y 1,6 s en la 3.

**Pausa vulnerable**: después de cada ataque fuerte (o al final del combo) baja cerca del agua jadeando, te mira y
retrocede despacio. Si tiene peces en las garras, **cada impacto le hace soltar uno** (el pelícano los suelta siempre;
los demás, fuera de la pausa, a veces). Si no los rescatas, se los lleva y se los come.

Si te escondes en lo hondo y el jefe no bucea, ataca a los peces más seguido. Los peces **aturdidos** flotan panza arriba
unos segundos (cualquier ave los atrapa fácil) y los **lanzados** pueden caer en la orilla: si no vuelven al agua, se asfixian.

### Sonido (`Assets/Scritps/Audio`)
- `Sfx.Play(Sonido.X, posición)` / `Sfx.Play2D(Sonido.X)` / `Sfx.Loop(...)`. Los nombres están en `Sonido.cs`.
- Los clips están en `Assets/Resources/Sonidos/<Nombre>.wav`. Las variantes `<Nombre>_2`, `_3`… se eligen al azar.
- **Para poner un sonido propio, reemplaza el `.wav` con el mismo nombre.** No hay que tocar código.
- Los actuales los genera `Herramientas/Sonido/generar_sonidos.py` (síntesis con numpy). Si lo vuelves a ejecutar, pisa los `.wav`.
- `GameAudio` se agrega solo al jugador:
  - Disparos, golpes al traje y alarma con poca armadura.
  - Propulsor, dash y turbo.
  - Ambiente del lago y bajo el agua. Bajo el agua todo se oye apagado (filtro en el AudioListener).
- **Volúmenes** (Menú principal > **AJUSTES**, y la ficha **SONIDO** de la pausa): tres deslizadores, se oyen al momento y se guardan solos en PlayerPrefs.
  - **Volumen general** (`Volumen`, `Sfx.Volume`, 80 % por defecto): todo lo que se oye.
  - **Música** (`VolumenMusica`, `Music.Volume`, 70 %).
  - **Efectos** (`VolumenEfectos`, `Sfx.EffectsVolume`, 100 %): todo lo que pasa por `Sfx` (también los bucles del propulsor y del ambiente).

### Música (`Assets/Resources/Musica`, `Music.cs`)
Música original compuesta para el juego (partituras en `Herramientas/Musica/componer_musica.py`, tocadas con los instrumentos de la colección FluidR3_GM, licencia MIT):

| Pista | Dónde suena | Cómo es |
|---|---|---|
| **Menu** "El Traje" | Menú principal y el Taller (visitas y sala cooperativa) | Épica, Re menor, 80 s en bucle: empieza bajo el agua (celesta, coro, pads), el tema entra en las trompas sobre el motor de cuerdas y estalla con trompetas, coro, taikos y timbales |
| **Juego** "Batalla en el lago" | La partida (Historia, Supervivencia y Cooperativo) | Acción, Mi menor, 73 s en bucle: cuerdas y bajo que empujan, batería y taikos, el tema en trompas y trompetas. Va más baja que los efectos |
| **Carga** "Bajo la superficie" | Pantalla de carga (si la escena que viene usa otra pista) | Tranquila, 25 s en bucle: pads, cristal y arpa |
| **Derrota** | Al perder (traje destruido, peces cazados, cae el equipo) | Lamento de unos 18 s (con su cola): cuerdas y trompa que bajan, coro y timbal. Después, silencio |
| **Victoria** | Al ganar un nivel | Fanfarria de 8 s en Re mayor |
| **Historia** "Cuentos del lago" | Los cómics (los que no dicen otra cosa) | Fa mayor, 46 s en bucle: arpa, pizzicato, la flauta con el tema en mayor y el clarinete; tierna y con ganas de aventura |
| **Amenaza** "Sombra en el cielo" | Los cómics de antes de un jefe | Re menor, 38 s en bucle: chelos en semicorcheas, pedal grave, taikos, trompas con el tema y coro |
| **Creditos** "El lago a salvo" | El cómic final y los créditos | Re mayor, 96 s en bucle: el tema en mayor, de la trompa sola a toda la orquesta con coro, y vuelve a la calma |

- Cambia de pista con un fundido cruzado; en la pausa baja; no la apaga el filtro de "bajo el agua".
- **Para usar una música propia**, reemplaza el `.ogg` con el mismo nombre (si falta, no suena y no da error; sin Derrota/Victoria vuelven los sonidos de antes).
- **Para retocar la música**: cambia las notas en `componer_musica.py` y ejecútalo desde la raíz del proyecto (`python3 Herramientas/Musica/componer_musica.py`, o solo una: `... Menu`). Necesita `fluidsynth`, `fluid-soundfont-gm`, `ffmpeg` y `pip install mido numpy`. Los bucles se tocan tres veces y se queda la del medio, así empalman sin corte.

### Archivo de aves: bocetos (`Herramientas/Archivo`)
Los dibujos del Archivo (`Assets/Resources/Archivo/<archivo del Ave>.png`, 512×512 con transparencia) son bocetos holográficos hechos a partir de los modelos de las aves, en dos pasos:
1. `render_aves.py` (Blender como módulo `bpy`, Cycles en CPU): renderiza cada modelo de `Assets/Models/Aves` de 3/4 en dos pasadas (luz y normales).
   `python render_aves.py <carpeta_de_salida>`
2. `bocetos.py` (numpy + Pillow): convierte esos renders en boceto azul eléctrico (contornos dobles, sombreado a rayas, círculo de construcción, brillo y líneas de escaneo) y escribe los `.png` con su `.meta`.
   `python bocetos.py <carpeta_de_los_renders>`
El modelo del **Piquero** (piquero de patas azules con gafas de aviador en la frente, cuerpo de torpedo blanco, alas
cafés y pico largo) sale de `Herramientas/Modelado/aves/Ave_Piquero.py` con el kit de aves (`kit.py`, GUIDs en `guids.json`).
**Para usar un dibujo propio**, reemplaza el `.png` con el mismo nombre que el archivo del Ave (por ejemplo `Ave_Gaviota.png`). Si un Ave no tiene dibujo, su ficha sale sin boceto.

### Cómics de la Historia: dibujos 2D de caricatura (`Herramientas/Comics`)
Las 34 viñetas de los 10 cómics (`Assets/Art/Comics/<viñeta>.jpg`, 1380×660) siguen el **dibujo 2D de referencia del
protagonista**: contornos negros gruesos, colores planos y vivos, una sola sombra plana por pieza y sin texturas. El
protagonista se dibuja con las medidas tomadas de ese dibujo (las constantes `H_*` de `personajes.py`: cabeza en cúpula,
borde del casco en dos tonos, auriculares de tres láminas, cuello en segmentos, armadura en placas con biseles, luz del
pecho en trapecio, hombreras y aletas con nervios) y gira con el parámetro `vista` (0 = de frente, 1 = de costado), así
se ve igual desde cualquier ángulo. Los peces del lago, las aves, los jefes y el bagre usan el mismo trazo. Cada viñeta cuenta **una sola acción** con el protagonista grande y al frente, fondo simple, onomatopeyas
(¡TAC!, ¡SPLASH!, ¡POP!, ¡KRIIII!), globos ("¡BASTA!", "...") y rótulos cuando ayudan (escafandra, propulsor, pistola de
agua). La esquina de arriba a la izquierda queda libre: ahí el juego pone el recuadro del texto.

**La historia** (`guion.py`): un pez pequeño se cansa de que las aves se lleven a su cardumen, se arma un traje con la chatarra del fondo del lago (un frasco de escafandra, un propulsor y una pistola de agua) y sale volando a pelear. Después del nivel 3 conoce al viejo bagre mecánico del Taller, que le mejora el traje. Vence a la Garza Gris Gigante, al Pelícano Saco Sin Fondo (desde ahí otros peces se ponen traje: los defensores), al Cormorán Rey y a la Reina Águila Marina; el lago vuelve a la calma y el traje queda en la vitrina del Taller… "por si algún día vuelven las aves".

Cómo se hacen (solo numpy y Pillow, sin Blender):
- `lapiz.py`: el lienzo de dibujo. La misma escena se dibuja en tres modos: **palito** (guion gráfico con monigotes,
  flechas y notas), **caricatura** (el dibujo terminado, el que usa el juego) y **lápiz** (una versión a lápiz que se
  conserva para bocetos).
- `personajes.py`: el pez (con y sin traje, el traje vacío de la vitrina), los peces del lago, los defensores, las
  gaviotas, los 4 jefes y el bagre mecánico.
- `objetos.py`: el entorno y la utilería: nenúfares, juncos, algas, rocas, sol, nubes, orillas, el fondo del lago, la
  chatarra (neumático, lata, frasco, motor viejo, engranajes), el Taller, gotas, burbujas, flechas y notas.
- `escenas.py`: qué se ve en cada viñeta (una función por viñeta, con el mismo id que `guion.py`).
- `dibujar_vinetas.py`:
  1. **Guion gráfico** (las ideas con palitos): una hoja por cómic en `Herramientas/Comics/guion_grafico/<Cómic>.png`.
     `python3 Herramientas/Comics/dibujar_vinetas.py guion`
  2. **Las viñetas terminadas** en `Assets/Art/Comics/<viñeta>.jpg` (con su `.meta`; los existentes se conservan, así
     los cómics no pierden la referencia). `python3 Herramientas/Comics/dibujar_vinetas.py vinetas [viñeta ...]`
     Para revisar sin tocar el juego: `... prueba <carpeta> [viñeta ...]` (guarda el guion y el dibujo en PNG).
     Las hojas con los dibujos terminados: `... hojas_lapiz [carpeta]`.
- `asignar_vinetas.py`: pone los dibujos y los textos de `guion.py` en los cómics (`Assets/Data/Comics`); solo hace
  falta si cambian los ids o los textos. `python3 Herramientas/Comics/asignar_vinetas.py`

**Para usar un dibujo propio** (por ejemplo cuando tengas un artista), reemplaza el `.jpg` de la viñeta con otra imagen del mismo nombre (mejor del mismo tamaño o la misma proporción 2,1:1) o arrastra otro Sprite a **Image** en el cómic. **Para cambiar un texto**, edítalo en el cómic (Inspector) o en `guion.py` y ejecuta `asignar_vinetas.py`.

**Rendimiento**: se importan como Sprite sin mipmaps, con compresión normal y **crunch** (la build pesa poco) y un tope de 2048 px. Ocupan cerca de 0,5 MB cada una en memoria y unos 150 KB en el proyecto (JPG de calidad 92).

### Vegetación y ambiente del lago
Todo se agrega solo al darle Play en la escena del lago (`LakeDecorator` y `LakeAmbience`), sin tocar la escena.
Por eso, sin Play, la escena se ve con el cielo viejo y sin vegetación.

**Verlo en el editor sin darle Play**: menú **Herramientas > Lago**:
- **Vista previa en el editor**: genera la vegetación y aplica el cielo, la niebla y la luz (tarda unos segundos).
- **Regenerar vista previa**: después de cambiar `Decoracion_Lago`.
- **Quitar vista previa**: la borra y deja el cielo y la luz como estaban.

La vista previa **no se guarda en la escena**: sus objetos son temporales y el cielo y la luz originales se vuelven a poner
antes de guardar, al darle Play y al cerrar la escena. Al darle Play se esconde y el juego genera lo suyo; al volver de Play
reaparece sola. Las hojas, el polen y los efectos bajo el agua solo se ven en Play. La opción queda marcada en el menú
mientras está encendida.

**Vegetación por zonas** (`Decoracion_Lago`). Sigue cómo crecen las plantas en un lago de verdad: del agua hacia afuera,
plantas sumergidas → hojas flotantes → plantas emergentes en el agua baja → franja leñosa de la orilla → pradera → bosque.

| Zona | Distancia a la orilla | Qué hay |
|---|---|---|
| Fondo del lago | dentro del agua | Pradera de pasto acuático, algas (altas, tupidas y brillantes), piedras, troncos y chatarra |
| Superficie | 2–25 m hacia dentro | Nenúfares en grupos (nunca en el centro, que queda libre para jugar) |
| Agua baja (hasta 1,6 m de profundidad) | 0–13 m hacia dentro | Juncos y totoras (unos 3 m de alto) |
| Orilla | −3 a 8 m | Hierba alta y juncos |
| Pradera | 2–60 m | Sauces llorones (unos 16 m) en los primeros metros, hierba, flores y arbustos sueltos |
| Borde del bosque | 12–120 m | Abedules (tronco blanco, copa verde amarilla), árboles de hoja ancha (unos 20 m), arbustos y helechos |
| Bosque cercano | 45–120 m | Pinos, pinos esbeltos y abetos (17–25 m) en grupos, con helechos al pie: lo que se ve desde el lago, más tupido |
| Bosque lejano | 120–250 m | Más pinos y abetos, en grupos más grandes |

- **Tamaño**: el pez mide unos 2 m; los árboles se colocan a 1,7–2,6 veces el tamaño del modelo (pinos de 17 a 25 m), los
  arbustos y la hierba a 1,3–2,6 veces y las plantas del agua a 1,1–1,9 veces (`Scale Range` de cada entrada).
- **Reparto parejo**: cada grupo se coloca en una casilla distinta de una rejilla que cubre toda su zona (en orden al azar),
  así no quedan claros grandes ni montones. Con `Seed` cambia el reparto.

- Los árboles tienen colisión en el tronco (el jugador choca y las aves los esquivan). Las plantas chicas no tienen colisión ni proyectan sombra, y desaparecen de lejos (`Cull Screen Size`).
- Junto a la orilla nada alto pasa de 20 m sobre el agua (`Max Top Above Water`, más 1 m por cada metro que se aleja): espacio para las aves. El centro del lago y la salida del jugador quedan libres.
- En total son unos 12.400 objetos. Si el juego va lento, baja primero `Count` de la hierba, las flores, los helechos y el pasto acuático.
- Hierba, flores, juncos, totoras, helechos y árboles se mecen con el viento. Los nenúfares flotan y giran despacio.
- **Para cambiar cuánto hay de cada cosa**, edita la entrada en `Decoracion_Lago` (`Count`, distancias, escala...). Cambia `Seed` para otro reparto.
- Si alguna vez generaste la decoración en el editor y la guardaste en la escena, presiona **Generar ahora** en `LakeDecorator` (o marca `Regenerate On Play`) para que aparezcan las plantas nuevas.

**Modelos** (`Assets/Models/Entorno`, mismo estilo de plastilina que el pez y las aves; se generan con
`Herramientas/Modelado/entorno/build_all.py`): Pino_A, Pino_B, Abeto, Abedul, Arbol_Hoja, Sauce, Arbusto, Helecho, Hierba,
Flores, Juncos, Totora, Nenufar y Pasto_Acuatico (más los del fondo). Cada uno es un script en esa carpeta; se cambia y se vuelve a ejecutar.

**Cielo, niebla, luz y viento** (`LakeAmbience`, se crea solo como "AmbienteLago"):
- **Cielo estilizado** (`Cielo_Lago`): degradado azul, sol con halo cálido y nubes pintadas (lado iluminado y sombra en bloques) que se mueven con el viento. Todos sus colores y la cantidad de nubes se ajustan en el material.
- **Niebla de distancia** del color del horizonte (exponencial al cuadrado, densidad 0.0026): de cerca no se nota; a 150 m un 14 % y lo muy lejano se funde con el cielo. Da profundidad sin tapar la pelea.
- **Luz ambiente** en degradado (cielo / horizonte / suelo) y un tono cálido de media mañana en el sol (no cambia su intensidad ni dirección).
- **Viento con ráfagas**: cambia la fuerza del vaivén de las plantas, la velocidad de las nubes y la cantidad de hojas que caen. Su dirección gira un poco con el tiempo.
- **Bajo el agua**: con la cámara bajo la superficie la niebla cambia al instante por una densa del color del agua (más oscura en lo hondo): de cerca se ve bien, a 10 m un 30 % borroso, a 20 m un 76 % y a 30 m casi nada. Al salir vuelve la niebla de aire en un instante. Se suma al filtro azul del `Underwater Volume`.
- **Ciclo de día, tarde y noche**: en Supervivencia avanza (un día completo dura `Day Length Minutes`, 10 min de juego,
  y sigue donde quedó al volver del Taller; cada partida empieza de mañana). En la **Historia cada nivel tiene su hora**
  (campo **Time Of Day** del Nivel: Día, Tarde, Atardecer, Noche o Amanecer) y queda **fija** todo el nivel (sin avisos).
  Sale en el mapa ("... PECES · NOCHE") y en el cartel del principio del nivel. Las horas de los 20 niveles:

  | Hora | Niveles |
  |---|---|
  | Día | 1, 2, 4, 6, 10 (Pelícano), 15 (Cormorán Rey) |
  | Tarde | 3, 7, 11, 16 |
  | Atardecer | 8, 12, 20 (Reina Águila, cielo rojo) |
  | Noche | 9, 13, 17, 18, 19 |
  | Amanecer | 5 (Garza Gris, entre la niebla), 14 |

  - **Día** (lo de siempre) → **tarde** dorada → **atardecer** naranja y rosa (el sol se pone detrás del horizonte) →
    **anochecer** azul → **noche** con luna y estrellas que titilan → **amanecer**.
  - El sol cruza el cielo de verdad (la luz direccional gira y sus sombras también); de noche la luz es la de la luna,
    azulada. Cambian también la luz ambiente, la niebla, las nubes y el **tono del agua** (de noche se oscurece y se azula).
  - **La noche no es oscura**: cielo azul marino, luna, nubes con borde claro y luz ambiente azul con la que se ve bien
    el lago. Más clara o más oscura con `Night Brightness`.
  - El casco avisa "ATARDECE SOBRE EL LAGO", "CAE LA NOCHE" y "AMANECE".
  - Para mirar una hora en el editor: con Play, mueve `Preview Time Of Day` (0 amanecer, 0,25 mediodía, 0,47 tarde,
    0,55 atardecer, 0,8 noche; -1 = avanza sola).
  - El día sale del material `Cielo_Lago` y de los colores del Inspector; se usa una copia del material, así que el
    archivo del proyecto no cambia.
- **Para volver al cielo anterior**: agrega `LakeAmbience` a mano a la escena y desmarca `Use Stylized Sky` (lo mismo con la niebla, la luz o el sol).

| Campo de LakeAmbience | Defecto | Qué hace |
|---|---|---|
| Use Stylized Sky / Sky Material | ✔ / vacío (= Cielo_Lago) | Cielo del juego |
| Fog / Fog From Sky / Fog Color / Fog Density | ✔ / ✔ / celeste / 0.0026 | Niebla de distancia (del color del horizonte) |
| Set Ambient / Ambient Sky, Equator, Ground | ✔ / azul, verde gris, tierra | Luz ambiente en degradado |
| Tint Sun / Sun Color | ✔ / blanco cálido | Tono del sol |
| Wind Direction / Wind Strength / Gust Strength / Gust Period / Cloud Drift | (0.94, 0, 0.34) / 1 / 0.6 / 9 s / 0.01 | Viento y ráfagas |
| Underwater Fog / Water Fog Shallow, Deep / Water Dark Depth / Water Fog Density / Water Fog Fade Out | ✔ / verde azulado claro, oscuro / 8 m / 0.06 / 6 | Visibilidad bajo el agua |
| Ambient Effects | ✔ | Hojas, polen, niebla baja y efectos bajo el agua (`AmbientParticles`) |
| Day Cycle In Survival / Day Cycle In Story | ✔ / ✘ | Ciclo en Supervivencia. En la Historia la hora la pone cada nivel; marcado, además avanza |
| Day Length Minutes | 10 | Minutos de juego de un día completo |
| Night Brightness | 0.55 | Qué tan clara es la noche (1 = casi como el día) |
| Story Start Time | 0.2 | Hora de la Historia si no hay nivel (por ejemplo, en pruebas) |
| Preview Time Of Day | -1 | Fija la hora para probar (-1 = avanza sola) |

**Efectos ambientales** (`AmbientParticles`, siguen a la cámara y no se emiten bajo el agua):
- **Hojas** que caen de los abedules, sauces y árboles de hoja cercanos (hasta 55 m). Giran en el aire, el viento las lleva y las que llegan al agua se quedan flotando hasta desvanecerse. Colores de verde a naranja; caen más con las ráfagas.
- **Polen y motas de luz** cálidas flotando despacio alrededor de la cámara.
- **Niebla baja** sobre el agua: velos suaves que se mueven con el viento, siempre a más de 14 m de la cámara.
- **Bajo el agua**: partículas en suspensión flotando alrededor de la cámara, rayos de luz que bajan desde la superficie (más fuertes cerca de ella) y burbujas que suben.

### El Taller (escena Taller, `WorkshopScene`)
Una **cueva bajo el lago** convertida en el taller de un inventor (referencias: el taller de Tony Stark en las películas
de Iron Man y cuevas submarinas estilizadas). Todo se arma por código al abrir la escena:
- **Cueva**: estalactitas en el techo y estalagmitas junto a las paredes, cristales que brillan (con luz), algas, la
  **superficie del lago** vista desde abajo en el techo (ondula), rayos de luz, **cáusticas** que se mueven en el suelo,
  burbujas y un cardumen nadando cerca del techo.
- **Sala de armaduras**: una repisa alta al fondo con pasarela, baranda y luz de borde, y tres **vitrinas** iluminadas con
  trajes viejos: Mk I (hierro gris), Mk II (plata) y Mk III (rojo y oro).
- **Mesa holográfica** con el traje en holograma girando, parpadeando y con anillos que suben.
- **Brazo robótico** junto al traje: se mece apuntando al traje y **suelda** (chispas y destellos) durante la instalación.
- **Monitores** con interfaces que brillan, **lámparas colgantes** y la **mesa de chatarra** con tablero de herramientas,
  morsa, flexo y cajonero.
- **El mecánico**: un bagre de canal erguido, con gafas, delantal de cuero, ocho barbillas y una llave inglesa.
- **Peces del taller**: nadan acostados boca abajo, como los del lago. Uno de los alevines y dos del cardumen llevan el
  traje de los defensores, con sus colores (`Helper Suit Model` y `Helper Materials`).
- **La escafandra del traje es transparente** en el traje del soporte: a la pieza "Vidrio" se le pone
  `Visor Glass Material` (Eskafandra).
- **Los trajes de las vitrinas están vacíos**: sin el pez adentro (se ocultan la cabeza, los ojos, el cuerpo y las aletas)
  y con la escafandra **blanca**.
- Al **instalar** una mejora, los planos se desvanecen (el elegido un poco después) para que se vea el taller de fondo.
- **En Supervivencia** se viene cada 5 oleadas (después de cada jefe) y aquí se repara el traje: el subtítulo dice "SUPERVIVENCIA · OLEADA n SUPERADA · MEJORA m",
  las mejoras son solo de esa partida y los botones son SIGUIENTE OLEADA y SEGUIR SIN MEJORA (ver
  [Modo Supervivencia](#modo-supervivencia-oleadas-sin-fin)).

Modelos (en el componente WorkshopScene, todos hechos con `Herramientas/Modelado/entorno`): `Mechanic Model`
(Mecanico_Bagre), `Bench Model` (Mesa_Chatarra), `Display Case Model` (Vitrina_Traje), `Holo Table Model` (Mesa_Holo),
`Monitors Model` (Pantallas_Taller), `Arm Base / Segment / Claw Model` (BrazoRobot_*), `Stalactite Model` (Estalactitas)
y `Crystal Model` (Cristales_Cueva). Si falta alguno se usa una figura simple.
Para regenerarlos: `python Herramientas/Modelado/entorno/build_all.py Mecanico_Bagre Mesa_Holo ...` (los objetos del
Taller están todos en `Taller_Props.py`; el traje de los defensores en `Traje_Defensor.py`).

### Pantalla de carga (`LoadingScreen`)
Sale cada vez que cambias de escena: jugar un nivel, repetirlo, el siguiente, volver al mapa o al menú, e ir al Taller.
Tapa la pantalla, carga la escena en segundo plano (barra y porcentaje) y se queda hasta que la escena terminó de
armarse (la vegetación, los peces, las aves y el casco hacen lentos los primeros cuadros); mientras tanto el juego está
en pausa. Muestra un consejo al azar. Se crea sola (no hay que ponerla en las escenas). Si das Play directo en una escena
desde el editor no aparece.

### Otros
- **Damageable** (cada pájaro): `Max Health` = Health del tipo × multiplicador de la oleada. `Destroy On Death` = ✘ (la muerte la maneja BirdAI).
- **AmmoPickup** (cada cápsula):
  - `Ammo` = Ammo Per Pickup.
  - `Bob Amplitude` 0.25, `Bob Speed` 1.6, `Spin Speed` 90: flotación y giro.
  - `Pickup Radius` 1.8: distancia para recogerla.
  - `Collect Prefab` = Pickup Collect Prefab.
- **WaterInteractor**: `Size`, `Min Speed`, `Wake`, `Wake Interval` y `Wake Min Speed` controlan el tamaño de la salpicadura, la velocidad mínima para salpicar y las ondas al moverse rozando el agua. El código lo pone con:
  - Jugador: size 1.3, ondas desde 4 m/s.
  - Peces: size 0.8, salpica desde 1 m/s.
  - Pájaros: size 1.5, ondas desde 4 m/s.
- **Projectile** (en el prefab de la bala):
  - `Damage` 10 (lo ajusta el disparo).
  - `Life Time` 3 s.
  - `Impact Effect Prefab`.
  - `Water Slowdown` 0.55: freno al entrar al agua.
  - `Trail Length` 14 m: largo de la estela (la cargada 1.7×, la burbuja 0.4×).
  - El Rigidbody del prefab está sin gravedad, interpolado y con detección continua (el código lo asegura igual al crearla).

---

## 11. Cosas a revisar en la escena

1. **PlayerController_Base > Ground Layer**: en la escena está en "Water", pero ya no importa: al empezar, el código agrega solo la capa del terreno y avisa en la consola. Si quieres quitar el aviso, ponlo en **Default**.
2. **"Main Camera " duplicada**: quedó desactivada. Bórrala. Solo debe haber una cámara activa (`PlayerCamera`) y un AudioListener.
3. **Build Settings**: tienen que estar `MainMenu` (primera), `SampleScene` y `Taller`. Si falta una, los botones JUGAR, MAPA o MENÚ PRINCIPAL no podrán cargarla (sin `Taller` tampoco hay visitas al Taller, sala cooperativa ni fondo del menú).
4. Se borraron los campos que ningún script usaba (inclinación vertical, física vieja del agua y salpicaduras del jugador, colores "normales" de la UI, salpicadura de pájaros y balas) y los scripts viejos `EnemyBird` y `EnemyCollision`. Si la consola avisa de un *missing script* en algún objeto o prefab, quítale ese componente vacío.
5. `Assets/Niveles/Nivel_1` (tu archivo anterior) no se usa: los niveles del juego son los de `Assets/Data/Niveles`. Puedes borrarlo cuando quieras.
6. Si al darle Play **no aparecen peces ni pájaros**, mira la consola. Lo más común es "GameDirector: no hay agua...": revisa que Lago_Agua esté dentro del hueco y pulsa *Reconstruir agua*.
7. Si un modelo de pez sale diminuto o de lado: revisa que `Fish_Swim.fbx` tenga **Preserve Hierarchy** activado (pestaña Model).
8. **El terreno en las builds.** En el editor, `TerrainStylizer` pinta el terreno al darle Play sobre una copia (los archivos no cambian). En una build eso dejaba un terreno que se choca pero **no se dibuja** (se ve el cielo en lugar del suelo, los árboles flotando y el borde del agua en escalones). Ahora:
   - Antes de cada build, `TerrainBuildPaint` (`Assets/Scritps/Editor`) pinta los 9 terrenos **de verdad** y los guarda, si todavía no lo estaban (lo mismo que **Herramientas > Terreno > Pintar terreno (permanente)**). La primera build tarda unos segundos más; las siguientes no tocan nada.
   - Por eso, después de esa primera build, los archivos `TerrainData_*.asset` y `New Terrain 1.asset` aparecen modificados: súbelos al repositorio.
   - Si cambias las capas o los valores del `TerrainStylizer`, usa otra vez **Herramientas > Terreno > Pintar terreno (permanente)** antes de la build (si el terreno ya tiene esas 6 capas, la build no lo vuelve a pintar).
   - En la build el terreno nunca se cambia por una copia. Cada vez que carga el lago, la build escribe en `Player.log` cómo quedó cada terreno (activo, si se dibuja, sus capas, su material y si la cámara lo ve). En Windows está en `%USERPROFILE%\AppData\LocalLow\DefaultCompany\Fish Out of Water\Player.log` (busca "TerrainStylizer").
9. **La niebla en las builds** (la de bajo el agua, que no deja ver lejos; la bruma del horizonte y la de la cueva del Taller). Las escenas tienen la niebla apagada y el código la prende al jugar (`LakeAmbience`, `WorkshopScene`). Con la opción de Unity en "Automatic", la build quitaba los shaders con niebla porque ninguna escena guardada la usaba: en el editor se veía, pero en la build (y por eso en el cooperativo en línea) bajo el agua se veía todo, aun lo lejano. Ahora **Project Settings > Graphics > Shader Stripping > Fog Modes** está en **Custom** con **Exponential** y **Exponential Squared** marcados (Linear no se usa). No lo vuelvas a poner en Automatic.


### Estilos (skins) del pez
En el menú **COOPERATIVO**, el botón **ESTILOS** (abajo a la derecha) abre un panel con tres tarjetas: **ORIGINAL**,
**NEÓN ABISAL** (cara magenta, aletas turquesa, traje morado oscuro) y **SOL DORADO** (cara violeta, aletas doradas,
traje dorado). El elegido queda marcado y se guarda (PlayerPrefs `FOW_Estilo`); se usa en todos los modos y, en
cooperativo, los demás te ven con él (en la sala de espera y en el lago).
- `SkinCatalog.cs`: la lista de estilos y cómo se aplican (cambia la textura de los materiales del pez y del traje).
  - **Por qué antes no se veía**: el modelo (`PESCAO.fbx` / `Fish_3DModel.fbx`) viene de Maya con materiales
    *aiStandardSurface* de Arnold (`Body_Color` el pez, `aiStandardSurface2` el traje, `Glass` el vidrio). Con
    *Material Creation Mode = Import via MaterialDescription*, Unity les pone su shader **Arnold Standard Surface**, que
    guarda la textura en `_BASE_COLOR_MAP` y el color en `_BASE_COLOR`, no en `_BaseMap` / `_BaseColor` como el Lit de
    URP. El código viejo solo cambiaba `_BaseMap`, así que no cambiaba nada. Ahora busca en el shader de cada material
    sus propiedades de textura y color base (sirve para Arnold, Lit u otro).
  - Cada modelo recibe sus propias copias de los materiales (el tuyo, el de cada compañero y cada traje de la sala no
    se pisan) y el Original vuelve a una copia del material tal como venía.
  - Dónde se aplica: el pez del **menú** (cambia en cuanto eliges el estilo), los trajes de la **sala de espera** (se
    vuelven a vestir si cambia el estilo de alguien en la lista de jugadores), **tu pez** en el lago y las **copias de
    tus compañeros** (con su estilo; con el Original, el traje toma el color de su casilla).
  - Si un estilo no se pudiera poner, la consola avisa una vez con la lista de materiales y shaders del modelo
    ("SkinCatalog: no se pudo poner el estilo...").
- Las texturas: `Assets/Resources/Skins/<Estilo>/Cuerpo.png`, `Armadura.png` y la vista previa `Vista.png`.
- Para rehacerlas: `python3 Herramientas/Estilos/estilos.py` (recolorea las texturas del modelo: tono de la cara y de
  las aletas, y un degradado nuevo para el traje) y `python Herramientas/Logo/render_pez_3d.py estilos` (las vistas
  previas con Blender).
- **Para agregar otro estilo**: súmalo a `ESTILOS` en `estilos.py` y a `SkinCatalog.All` (con el mismo nombre de
  carpeta), corre los dos scripts y listo.


---

## 12. Celular (Android)

El juego se juega en celular y tableta con **controles táctiles**. En la PC no cambia nada: los controles táctiles solo
aparecen en celular / tableta (o si los activas a mano en AJUSTES). Código: carpeta `Assets/Scritps/Mobile`.

![Controles táctiles en un celular 20:9](Herramientas/Movil/vista_controles.jpg)

### Los controles (`TouchControls`)
Se ven solo mientras juegas (no en los menús, la pausa, las cinemáticas ni los cómics: ahí se toca la interfaz normal).

| Dónde | Control | Qué hace (equivale a) |
|---|---|---|
| Mitad izquierda | **Joystick flotante** | Aparece donde apoyas el pulgar. Arriba/abajo = avanzar/retroceder (W/S); a los lados = girar (A/D). Si el dedo se aleja mucho, la base lo sigue |
| Pantalla libre | **Arrastrar** | De fábrica (**ARRASTRAR EL DEDO: GIRA EL PEZ**) es como un juego de disparos de celular: a los lados **gira el pez** y arriba/abajo sube y baja la mira (la mira vuelve sola al centro de lado). Con **MUEVE LA MIRA**, el dedo mueve la mira libre (como el mouse). Si un ave queda cerca, la mira se le pega; sin tocarla 2 s, vuelve al centro |
| Abajo derecha (grande) | **DISPARAR** | Tocar = un disparo, mantener = ráfaga (clic izquierdo). Mientras lo aprietas, arrastrar el dedo también apunta. El anillo es la munición |
| | **VOLAR** | Propulsor (ESPACIO): mantener para subir; al soltarlo en el aire el traje **planea** (baja a 4,5 m/s gastando poco combustible: `PlayerController_Base > Touch Glide Fall Speed / Touch Glide Drain`). Varado en tierra, cada toque es un coletazo. El anillo es el combustible |
| | **TURBO** | Mantener = turbo (SHIFT); en el agua, un toque = impulso de nado |
| | **CARGA** | Disparo cargado (clic derecho): mantener y soltar cuando se llene el anillo |
| | **ESQUIVAR** | Hacia el lado al que empujas el joystick (Q/E). Sin empujar: desliza el dedo sobre el botón hacia un lado (o suelta: a la derecha) |
| | **BUCEAR** | Solo aparece en el agua (CTRL) |
| | **MISIL** | Solo con la mejora del Taller (F). Dice cuántos quedan; el anillo es la recarga |
| Arriba izquierda | **Pausa** y **Cámara** | Pausa (Esc; en Android también el botón Atrás) y cambiar de cámara (R) |
| Arriba derecha | **Arma** | Pistola de agua / metralleta de burbujas (1/2), solo cuando tienes la metralleta |

- **Ayuda de puntería más fuerte** que en la PC (`PlayerShooting > Touch Aim Assist Scale`, 2,2 veces los grados, mínimo
  8°): con el dedo se apunta menos fino que con el mouse.
- **Nunca dispara solo**: solo mientras mantienes **DISPARAR**. Con el botón apretado y un ave cerca de la mira, la
  mira **la sigue un poco** (suave, en ~0,3 s) y la bala va asistida hacia ella, así acierta; el botón brilla un poco
  más. Se apaga en AJUSTES (MIRA SIGUE AL AVE); la bala sigue asistida igual.
- **Tamaño**: se calcula con el alto de la pantalla (unidades de 720) y la **zona segura** (notch, esquinas redondeadas).
  En las tabletas no crecen de más (tope por el tamaño físico de la pantalla). Se puede agrandar o achicar en AJUSTES.
- Las **3 primeras veces** que se abre el juego aparece una ayuda: "MUÉVETE Y GIRA" (joystick) y "ARRASTRA AQUÍ PARA
  APUNTAR" (PlayerPrefs `FOW_TactilAyuda`).
- En modo táctil, en el casco el arco de munición sube un poco (`VisorAmmoHUD.TouchYOff`) para dejar libres los botones
  de abajo. Los textos que nombran teclas dicen el botón ("[VOLAR]" en vez de "[ESPACIO]", "toca para cambiar"...),
  los consejos de la pantalla de carga son otros y CONTROLES (menú) muestra los botones táctiles con sus íconos.
- Tocar la pantalla salta las cinemáticas (como Espacio/clic), cambia de compañero al mirar en cooperativo y salta los
  créditos.
- Cómo se conecta: los scripts del juego leen el estado estático de `TouchControls` además de sus teclas
  (`FireHeld`, `FlyHeld`, `MoveX`, `PointerPosition`...). Con los controles apagados todo vale 0 y nada cambia. En modo
  táctil los toques no hacen de clic del mouse (si no, tocar el joystick dispararía).
- Íconos: `Assets/Resources/Tactil/*.png`, los dibuja `python3 Herramientas/Movil/iconos_tactiles.py`. La imagen de
  arriba la arma `python3 Herramientas/Movil/vista_controles.py` (con los mismos números que `TouchControls.cs`).

### Ajustes (AJUSTES del menú y la pausa: ficha CONTROLES TÁCTILES)
La ficha sale en celular / tableta y en el editor (para probar). Se guarda sola (`MobileSupport`, PlayerPrefs):

| Opción | De fábrica | PlayerPrefs |
|---|---|---|
| ACTIVAR: AUTO / SÍ / NO | AUTO (sí en celular/tableta, no en PC) | `FOW_Tactil` |
| ARRASTRAR EL DEDO: GIRA EL PEZ / MUEVE LA MIRA | GIRA EL PEZ | `FOW_GiroArrastre` |
| MIRA SIGUE AL AVE (con DISPARAR apretado) | SÍ | `FOW_MiraSigue` |
| TAMAÑO DE LOS BOTONES | 100 % (75–135 %) | `FOW_TactilTam` |
| SENSIBILIDAD (giro y mira al arrastrar) | 100 % (40–200 %) | `FOW_TactilSens` |
| CALIDAD GRÁFICA: AUTO / BAJA / MEDIA / ALTA | AUTO (MEDIA con 8 GB de memoria o más, si no BAJA) | `FOW_Calidad` |

### Calidad gráfica del celular (`MobileSupport.Quality`)
Solo en celular / tableta (y en el editor con el Device Simulator). **En la PC siempre es ALTA = el juego de siempre.**
Lo de la decoración se aplica al cargar el nivel; lo demás, al momento.

| | BAJA | MEDIA | ALTA |
|---|---|---|---|
| Plantas chicas (pasto, flores, juncos, algas...; sin sombra) | 15 % | 35 % | 100 % |
| Árboles, rocas y arbustos | 45 % | 65 % | 100 % |
| Decoración prendida alrededor de la cámara (celdas de 40 m, `DecorationCells`) | 150 m | 200 m | toda |
| Hasta dónde dibuja la cámara del lago (la niebla se ajusta para fundirlo con el horizonte) | 300 m | 420 m | como en la escena |
| Se dejan de dibujar al verse chicas (× tamaño de corte) | ×2,3 | ×1,6 | ×1 |
| Sombras de la decoración | ninguna | solo árboles | todas |
| Plantas que se balancean (por cuadro / hasta) | 50 / 28 m | 120 / 45 m | las del DecorationSet |
| Partículas de ambiente / niebla baja | 35 % / no | 60 % / 40 % | 100 % |
| Luz de las cápsulas de munición | no (queda el halo) | sí | sí |
| Render Scale (dinámico, tope) | 0,6 | 0,7 | 0,85 |
| Sombras del sol | sin sombras | duras, hasta 30 m | 50 m |
| Nubes del cielo | livianas (7 ruidos por píxel en vez de 19) | livianas | completas |
| Animación de aves y peces fuera de cámara | no mueve los huesos | no mueve los huesos | normal |
| Pasos de física por segundo (física e IA) | 40 | 45 | 50 |
| Capas decorativas del casco (líneas de escaneo y reflejo del cristal) | no | no | sí |
| Terreno del lago: error de malla / textura de lejos / pasto | 16 / 35 m / 25 m al 25 % | 10 / 60 m / 40 m al 45 % | 6 / 150 m / 60 m al 80 % |
| **Exterior recortado**: los 8 terrenos de afuera (error de malla / capas) | 60 / solo la textura de lejos | 40 / solo la textura de lejos | normal |
| **Exterior recortado**: decoración hasta esta distancia de la orilla (el vuelo llega a ~170 m) | 130 m | 170 m | 250 m (toda) |
| Bloom | apagado | ¼ de resolución, sin filtro HQ | normal |
| LOD bias | 0,6 | 0,8 | 1 |

El recorte del exterior mantiene la misma densidad: si se recorta la mitad del anillo del bosque, van la mitad de los
árboles (`MobileSupport.DecorMaxShoreDistance`, en `LakeDecorator.PlaceEntry`). El terreno del lago es el que contiene
el centro del lago; los demás son el exterior (`MobilePerformance.TuneTerrain`).
Las entradas de la decoración con pocos objetos (troncos, ruedas, latas, baterías) no se reducen. Las posiciones son
las mismas (misma semilla): con menos cantidad solo se ponen las primeras.

RESTABLECER (menú) también vuelve estos a los de fábrica.

### Probar en la PC
- **Device Simulator** de Unity (pestaña Game > Simulator, elige un celular): el juego cree que es un celular y los
  clics son toques.
- O en el juego: AJUSTES > CONTROLES TÁCTILES > **SÍ**. El mouse hace de dedo (un dedo a la vez).

### Pantalla, rendimiento y ajustes del proyecto
- **Menús en pantallas anchas**: los lienzos de `MenuUI` usan "Expand" (siempre se ve entera el área de 1280 x 720 para
  la que están hechos; en 16:9 queda igual que antes y en los celulares de 19:9 o 20:9 se hace más ancho en vez de
  cortarse arriba y abajo). El lienzo del casco (`VistaInterior`) hace lo mismo al empezar (`FitWideScreens`).
- Al arrancar en el celular (`MobileSupport`): **60 cuadros por segundo** (Android trae 30), la pantalla no se apaga y
  **solo horizontal** (gira entre las dos posiciones horizontales).
- **`MobilePerformance`** (solo en el celular de verdad; en el editor no toca los archivos), según la calidad:
  resolución dinámica (si baja de ~48 cuadros por segundo dibuja a menos resolución y la sube cuando sobra), distancia
  de sombras, terreno sin sombra propia, menos detalle lejano, LOD bias y post-procesado (bloom liviano; motion blur, grano, destellos de lente, profundidad de
  campo, aberración y distorsión apagados). URP y los Volume se cambian por reflexión (este script no depende de esos
  paquetes); `Assets/link.xml` evita que la build los quite.
- **No tocar `Terrain.drawInstanced` en tiempo de ejecución.** Los terrenos de la escena están guardados sin
  instancias, así que la build no incluye esa variante del shader del terreno: prenderla en el celular dejó el terreno
  **invisible** (pasó en una versión anterior). Si algún día se quiere el terreno por instancias, hay que marcar
  *Draw Instanced* en cada Terrain de la escena y guardarla (así la build trae la variante).
- **Object pooling** (nada se crea ni se destruye en cada disparo o golpe: menos basura de memoria = sin tirones):
  - Efectos de un solo uso (`FXFactory.SpawnOneShot` → `FxPool`): impactos, fogonazos, chapoteos, cápsula recogida.
    Al terminar se apagan y vuelven al pool de su prefab; el siguiente se prende, se mueve y sus partículas y estelas
    arrancan de cero. Los prefabs con scripts propios se siguen creando y destruyendo (por seguridad).
  - Disparos del jugador (`PlayerShooting` → `Projectile`): un pool por tipo (normal, cargado, burbuja; las copias del
    cooperativo usan los mismos). Lo que se arma una sola vez (la estela, el aspecto de burbuja) se queda; el estado de
    cada disparo se reinicia (`ResetForReuse`, `Setup`, `Launch`) y las aves que atravesó un disparo perforante vuelven
    a chocar con él al reutilizarlo. Los disparos de los peces defensores no tienen pool (se destruyen como antes).
  - Proyectiles de las aves (`EnemyProjectile.Fire`): un pool por tipo (escupitajo, caca, pluma, bola de agua); vuelven
    al pool cuando su estela termina de desvanecerse.
- **Sin búsquedas en la escena** (`FindObjectOfType`, `FindObjectsByType`, `GameObject.Find`, `FindWithTag`) en el
  juego: se usan referencias registradas (`PlayerShooting.Instance`, `PauseMenu.Instance`, `LakeVolume.Instance`,
  `LakeWater.First`, `PlayerController_Base.FindLocal()` con su lista de peces, `EventSystem.current`,
  `Terrain.activeTerrains`, los Volume del `VolumeManager`). Solo quedan en herramientas del editor y en el diagnóstico
  del terreno de las builds de desarrollo. Los misiles usan el Rigidbody y el Collider guardados de cada ave
  (`BirdAI.Body`, `BirdAI.MainCollider`) en vez de `GetComponent` en cada cuadro, y cada disparo reutiliza la lista de
  colliders del pez en vez de crear un arreglo nuevo.
- **Lo que no se ve no se procesa** (celular, MEDIA y BAJA):
  - **Cámara del lago hasta 300 / 420 m** (`MobilePerformance`) con la niebla ajustada (`MobileSupport.MinFogDensity`,
    usada por `LakeAmbience`) para que en ese límite lo lejano ya esté fundido con el horizonte: no se ve el corte ni
    "aparecer" el terreno. El terreno, los árboles y las aves más lejanos no se dibujan.
  - **Decoración por celdas** (`LakeDecorator` + `DecorationCells`): cada objeto va en una celda de 40 x 40 m y solo se
    prenden las celdas a 150 / 200 m de la cámara (cada 0,25 s). Una celda apagada no cuesta nada (ni recorte, ni LOD,
    ni colisiones, ni dibujo). En la PC no hay celdas.
  - **Animadores con `CullUpdateTransforms`**: las aves y los peces que no se ven no mueven sus huesos (la lógica, el
    estado y los eventos siguen igual).
  - **Sombras**: en BAJA el sol no tiene sombras (ni se dibuja el mapa de sombras); en MEDIA, duras hasta 30 m.
  - **Cielo**: `CieloEstilizado.shader` tiene un modo liviano (`_FOW_CloudLite`, global): las nubes con menos octavas de
    ruido y sin la deformación de los bordes. En la PC vale 0 (completo).
  - **Interfaz del casco**: sin líneas de escaneo ni reflejo del cristal, y `cullTransparentMesh` en sus imágenes y en
    los controles táctiles (lo que está en alfa 0 no se dibuja; la interfaz va a resolución completa).
  - **Física e IA a 45 / 40 pasos por segundo** (`Time.fixedDeltaTime`); el movimiento se ve igual de suave porque los
    cuerpos están interpolados.
- **Peces y aves se preparan solos (`FishAI.Init`, `BirdAI.Init`)**: lo que antes hacía `Start` (el árbol de
  comportamiento, el lago, el modelo) se hace una sola vez en `Init()`, que llaman `Start` y también `FixedUpdate` /
  `Update` / `LateUpdate` si llegan primero. A los peces y aves creados en plena partida Unity les puede llamar
  `FixedUpdate` antes que `Start`, y eso daba `NullReferenceException` en `FishAI.FixedUpdate` (`tree` sin crear).
- **`MenuUI.EnsureEventSystem`** usa `EventSystem.current`; solo si todavía no hay uno activo revisa la escena, una
  vez, para no crear un segundo EventSystem.
- **Mesh LOD activado en los 213 modelos** (`generateMeshLods: 1` en sus `.meta`; Unity 6.2+): Unity genera versiones
  con menos triángulos y las usa sola cuando el objeto se ve chico; de cerca es el mismo modelo. La primera vez que
  abras el proyecto reimporta los modelos (tarda unos minutos).
- **Código**: las aves y el lago ya no usan `RaycastAll` (creaba arreglos nuevos en cada consulta: basura de memoria =
  tirones); usan un búfer fijo. En MEDIA y BAJA cada ave revisa obstáculos al frente un paso de física sí y otro no.
  El HUD del casco: el rumbo y la altitud solo arman su texto cuando cambia el número, y la munición, los medidores, la
  misión y el sonar tienen cada uno su propio lienzo (lo que cambia en uno no obliga a rearmar todo el casco).
- **`Mobile_RPAsset`** (solo celular): luces adicionales **por vértice** (las de los efectos cuestan mucho menos) y sin
  mezcla ni proyección de cajas de las sondas de reflejo. Calidad **Mobile**: presupuesto de rayos de partículas 64.
- **Importación para Android** (`Assets/Scritps/Editor/MobileImportSettings.cs`; en la PC no cambia nada): texturas como
  mucho de 1024 px (interfaz y viñetas 2048) comprimidas en el formato del celular, la música en streaming y los
  sonidos largos comprimidos en memoria. Se aplica sola cuando Unity importa cada archivo (al pasar a Android). Si ya
  tenías un ajuste de Android en un archivo, se respeta.
  - **Herramientas > Celular > Optimizar para celular (texturas, audio y modelos)**: lo aplica a todo de una vez y
    además activa **Mesh LOD** en los modelos (Unity 6.2+: versiones con menos triángulos que Unity usa sola cuando el
    objeto se ve chico; de cerca es el mismo modelo). Úsalo una vez antes de armar el APK y sube los `.meta` que
    cambien.
- La calidad **Mobile** (`Mobile_RPAsset`: Render Scale 0,8, sombras de 1024 a 50 m, sin sombras suaves) ya es la de
  Android e iPhone (Project Settings > Quality).
- **Project Settings > Player > Android** (ya cambiado en `ProjectSettings.asset`; revísalo si Unity estaba abierto al
  bajar los cambios):
  - Orientación: rotación automática solo entre las dos horizontales (vertical apagada).
  - **Render outside safe area**: apagado (el juego no se dibuja debajo del notch).
  - **Internet Access: Require** (para el cooperativo en línea).
  - **Package Name**: `com.DefaultCompany.FishOutOfWater` (cámbialo si quieres, por ejemplo con tu nombre).
  - Ya estaban bien: IL2CPP, ARM64 y Android 7.1 (API 25) como mínimo.

### Cómo armar el APK e instalarlo (paso a paso)
1. **Unity Hub > Installs** > el engranaje de tu versión de Unity > **Add modules** > marca **Android Build Support**
   (con **OpenJDK** y **Android SDK & NDK Tools**) > Install. Son unos GB; tarda.
2. En Unity: **File > Build Profiles** (o Build Settings) > elige **Android** > **Switch Platform**. La primera vez
   reimporta texturas y tarda un rato.
   Después: **Herramientas > Celular > Optimizar para celular** (una vez; tarda unos minutos).
3. Revisa que en la lista de escenas estén `MainMenu` (primera), `SampleScene` y `Taller`.
4. **Player Settings** (botón en la misma ventana) > Android: revisa lo de la lista de arriba (orientación, Internet,
   Package Name). En **Other Settings > Version** puedes poner la versión (ej. 0.2.0).
5. **Build** > guarda `FishOutOfWater.apk`. (Con **Build And Run** y el celular conectado por USB con la *depuración
   USB* activada, se instala y abre solo.)
6. Para instalarlo a mano: copia el `.apk` al celular y ábrelo; Android pide permiso para **instalar apps de fuentes
   desconocidas** (se da una vez a la app con la que lo abres: Archivos, Chrome...).
7. **itch.io**: en la página del juego > *Upload files* > sube el `.apk` y marca **Android** como plataforma (junto al
   `.zip` de Windows). Los jugadores lo descargan desde el celular y lo instalan igual que en el paso 6.
- Para **Google Play** hace falta un **App Bundle** (.aab, casilla "Build App Bundle") firmado con tu propia *keystore*
  (Player Settings > Publishing Settings) y la cuenta de desarrollador de Google; para itch.io basta el `.apk`.

### Medir el rendimiento de verdad (medidor, APK de medición e informe por USB)
Para no optimizar a ciegas: el juego mide solo y deja un informe que Claude puede leer.
- **Medidor en pantalla** (`Assets/Scritps/Mobile/PerfMonitor.cs`): **F3** en la PC, o un **toque rápido con TRES
  dedos a la vez** en el celular (se guarda). Arriba a la izquierda muestra, cada medio segundo:
  - **FPS** (verde ≥ 55, amarillo ≥ 40, rojo menos), ms por cuadro, **1 % bajo** y **peor cuadro** (los tirones).
  - **CPU** (hilo principal sin la espera del vsync), **dibujo** (hilo de render) y **GPU** en ms
    (`FrameTimingManager`; por eso *Frame Timing Stats* está activado en Player Settings), y **dónde está el límite**:
    - `GPU` → bajar resolución, sombras, efectos o transparencias.
    - `CPU-DIBUJO` → demasiados objetos o draw calls.
    - `CPU-CODIGO` → scripts, física o IA.
    - `ESPERA` → nada llega al límite: vsync o el celular caliente.
  - Draw calls, SetPass, lotes, triángulos y sombras (`ProfilerRecorder`, funcionan también en la build normal).
  - Resolución de dibujo (la dinámica), calidad, memoria, aves, peces y celdas de decoración prendidas.
  - Apagado no mide nada.
- **PRUEBA** (`PerfTest.cs`; **F4** o toque de **CUATRO** dedos; en el APK de medición corre **sola una vez**, a los
  25 s de estar jugando en el lago). Dura ~1 minuto y el juego se ve raro mientras tanto: es normal. Hace esto:
  - Apaga **una por una** las partes del juego. Cada una se apaga 1,2 s + 3 s medidos y se vuelve a prender igual
    que estaba:
    - resolución a la mitad, post-procesado, sombras, luces de efectos, cielo;
    - terreno, decoración, agua, partículas;
    - el dibujo de aves y peces, la interfaz;
    - el juego quieto (sin IA, física ni animación) y la cámara corta.
  - Mide los FPS sin cada una y deja una **tabla** en pantalla, ordenada (lo que más cuesta arriba, en rojo).
  - Escribe `[FOW-PRUEBA]` en el registro.

  Con una captura de esa tabla se sabe qué frena de verdad en ese celular. Mientras corre, la resolución dinámica y
  las sombras no cambian (`MobilePerformance.Hold`). Si cambia la escena, se corta y restaura.
- **Censo** (al empezar la PRUEBA y solo, 10 s después de cargar cada escena con el medidor prendido): recorre la
  escena una vez y anota qué hay prendido y visible, agrupado por objeto. Anota:
  - triángulos, dibujos y sombras;
  - luces, animadores, física, partículas y sonidos;
  - los scripts más repetidos;
  - la cámara, la niebla y el terreno.

  Da un tirón chico, por eso es solo a pedido.
- **Registro** (`adb logcat`, etiqueta Unity):
  - `[FOW-INFO]`: el celular y la GPU.
  - `[FOW-PERF]`: cada 5 s.
  - `[FOW-CENSO]`: el censo.
  - `[FOW-PRUEBA]`: la prueba.
- **Compilar** (`Assets/Scritps/Editor/FowBuild.cs`), en **Herramientas > Celular**:
  - **Compilar APK de medición**: rápida como la final, con el medidor prendido (define `FOW_MEDIDOR`). Es la que se
    mide.
  - **Compilar APK con Profiler (Development)**: se conecta al Profiler de Unity por USB (Window > Analysis >
    Profiler > elegir el celular) para ver función por función; corre algo más lenta.
  - **Compilar APK final**: sin medidor.
  - Quedan en `Builds/Android/`. También sin abrir Unity:
    `Unity -batchmode -quit -projectPath . -buildTarget Android -executeMethod FowBuild.AndroidMedicion -logFile Builds/build.log`.
- **Informe por USB** (`Herramientas/Movil/medir_celular.sh`, en Git Bash): con la *depuración USB* activada, ejecutá
  `bash Herramientas/Movil/medir_celular.sh -i Builds/Android/FishOutOfWater-medicion.apk -s 180`. El script:
  - instala el APK y abre el juego;
  - durante 3 minutos (mientras jugás un nivel con aves) guarda el registro, la temperatura y 4 capturas;
  - deja `Herramientas/Movil/Informes/<fecha>/informe.txt` con el resumen (FPS promedio, peor 1 %, CPU/GPU, límite),
    las mediciones, el censo y los errores.

  Subí esa carpeta con git (o pegá `informe.txt` en el chat) y Claude ve los números y las capturas.
- **Que Claude lo haga solo**: con la app **Claude** de escritorio en la PC (Ajustes > Claude Code > Remote Control,
  agregando la carpeta del proyecto) y el celular enchufado, la sesión puede pedir permiso para usar esa carpeta y
  ejecutar ahí:
  - la compilación de Unity en *batchmode*;
  - `adb install`, `adb logcat` y las capturas.

  Así mide, mira las capturas y corrige sin intermediarios.
