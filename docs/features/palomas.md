# Humanos vs. Palomas

Concepto elegido para December Jam · Título provisional

## Plan de la fase 1 · Diseño jugable y visual

Kratso coordina la [issue #4](https://github.com/Kratso/DecGameJam/issues/4). La entrega incluye este documento y sus ilustraciones, sin dependencias de Unity ni cambios en recursos compartidos. Las expansiones quedan para después del juego base.

Para aceptar la fase, el equipo debe poder comparar ejemplos visuales de los comportamientos de humanos, vecinos y palomas y seguir una ronda en el plano de cada mapa propuesto. Al revisar, abrir el Markdown en GitHub, comprobar las imágenes y localizar un recado, una ruta de camuflaje y un punto de ataque. Ejecutar también `python tools/check_repository.py`.

## Premisa

En los años 80, el gobierno de Reagan sustituyó las palomas por drones espía. Desde una cornisa, una de ellas acaba de ver a alguien esperar el autobús dos veces sin subirse. ¿Es un humano cumpliendo una tarea o un vecino con una rutina rara?

## Lobby y reparto de roles

Cada lobby admite hasta **12 jugadores**. Los vecinos automáticos no ocupan plazas. El anfitrión elige cuántas palomas habrá antes de empezar la ronda. Debe quedar al menos un jugador en cada equipo. Si alguien sale y la configuración deja de ser válida, el lobby pide al anfitrión que la ajuste antes del sorteo.

Al empezar cada ronda se sortean de nuevo los roles respetando la cantidad elegida. El resto de jugadores interpreta a vecinos de la plaza. Para probar el equilibrio, empezar con una paloma para 5 jugadores, dos para 8 y tres para 12. El anfitrión puede elegir otras proporciones.

## La ronda

- **Humanos.** Cada uno recibe una lista de recados. Tiene que completarlos y seguir vivo cuando se acabe el tiempo. Terminar pronto le permite elegir dónde pasar desapercibido, pero sigue en peligro.
- **Palomas.** Observan desde el aire, identifican a los humanos por su comportamiento y deben eliminarlos a todos antes de que se agote el reloj. Cuando hay varias, pueden repartirse la vigilancia y marcar sospechosos para sus compañeras. Una marca solo indica una sospecha.

## Primera prueba propuesta

Una plaza, una paloma, cuatro humanos, veinte vecinos automáticos y tres minutos. Cada humano recibe tres recados aleatorios que puede completar en cualquier orden. Los vecinos usan los mismos recorridos, animaciones y puntos de interacción que los jugadores.

| Recado | Qué puede delatar al humano | Cómo disimular |
|---|---|---|
| Comprar el periódico | Ir directo al quiosco en cuanto empieza la ronda | Esperar en la cola y pararse a leer |
| Echar una carta | Cruzar la plaza en diagonal al quedar libre el buzón | Dar el rodeo por el paso de peatones |
| Dar de comer a las palomas | Abandonar el banco en cuanto cuenta la tarea | Quedarse sentado aunque el reloj apriete |

### Jugar como paloma

El ciclo de caza consiste en elegir un puesto de observación, seguir a un sospechoso, anticipar su recorrido y lanzarse en picado. Desde arriba se ven los itinerarios. Para distinguir gestos y objetos pequeños hay que acercarse o posarse.

**Movimiento.** Cámara en tercera persona. WASD mueve en horizontal respecto a la cámara, espacio gana altura y Ctrl desciende. Al soltar los controles, la paloma frena y planea en círculos cortos. Cerca de una cornisa, farola o cable, E permite posarse y estabiliza la cámara. Espacio permite despegar. Probar primero vuelo libre con altura limitada por los tejados, sin combustible ni resistencia.

**Detección.** Mantener el botón derecho acerca la vista. Con el botón central se marca a un peatón visible. Cada paloma mantiene una sola marca, compartida con sus compañeras. Al perder contacto visual, queda una señal inmóvil en la última posición conocida durante tres segundos. Cualquier peatón admite la misma marca. Las tareas, la identidad y el progreso son privados.

**Ataque.** Mantener el botón izquierdo desde el aire o una percha muestra el punto de impacto previsto en el suelo. Soltar inicia un picado recto, sin seguimiento automático. El aleteo y la sombra avisan a los peatones. El primer peatón alcanzado muere de un golpe. Un toldo o un árbol puede bloquear la trayectoria. Si el objetivo cambia de dirección, la paloma puede fallar o alcanzar a un inocente.

| Resultado | Consecuencia inicial para probar |
|---|---|
| Humano eliminado | Dos segundos para remontar antes de repetir el ataque. |
| Picado al vacío o contra un obstáculo | Tres segundos para recuperarse sin poder atacar. |
| Vecino automático eliminado | Regreso a una cornisa y diez segundos sin volar ni atacar. Puede observar y marcar. Los vecinos cercanos huyen y se mezclan. |

El reloj sigue corriendo. La inmovilización solo afecta a la responsable. Con varias palomas, comprobar si pueden alternarse para barrer la plaza. Si ocurre, probar un presupuesto común de bajas civiles que haga perder al equipo al agotarse. Compararlo con el reinicio individual antes de combinar castigos.

**Prueba de equilibrio.** Jugar una ronda atacando al azar y otra siguiendo sospechosos, tanto con una paloma como con tres. Registrar bajas correctas, inocentes muertos, tiempo entre ataques y resultado. Con tres palomas y diez segundos de bloqueo individual, el equipo podría matar hasta unos dieciocho inocentes por minuto si ignoramos el tiempo de vuelo. Revisar también si la plaza pierde tanta población que los últimos humanos se quedan sin cobertura.

### Cómo mezclarse con los vecinos

La paloma ve qué hace cada peatón. Solo el humano ve si esa acción cuenta para su lista. Todos pueden usar cualquier punto de la plaza, repetir una acción o abandonarla antes de tiempo. Para la primera prueba, permitir completar los recados en cualquier orden.

| Punto | Cuándo cuenta el recado | Qué hacen también los vecinos |
|---|---|---|
| Quiosco | Recibir el periódico tras esperar turno | Compran, hojean el periódico o se marchan si hay cola. |
| Buzón | Terminar de echar una carta | Se detienen un instante y siguen hacia otra actividad o una salida. |
| Banco | Pasar 5 segundos seguidos dando de comer a las palomas | Se quedan entre 5 y 12 segundos, a veces leyendo después. |
| Parada | Esperar hasta que llegue el autobús | Algunos suben y otros dejan pasar el autobús. Los humanos también pueden subir y volver por otra parada si se implementa el trayecto. |
| Escaparate | Mirar el escaparate durante 4 segundos | Miran entre 4 y 10 segundos y a veces entran en la tienda. |
| Fuente | Llenar una botella | Beben allí o se llevan la botella y siguen andando. |

Empezar con quiosco, buzón, banco y escaparate. Sortear tres puntos distintos por persona. Dejar el autobús y la fuente para ampliar la plaza. Los tiempos son hipótesis para probar. El progreso individual se muestra en privado, sin destellos, sonidos de éxito públicos ni objetos que identifiquen al jugador.

### Rutinas de los vecinos

Cada vecino elige un plan corto, camina al siguiente punto, espera si está ocupado, interactúa y decide si continúa o se distrae. Al acabar, elige otro plan. Repartir a los vecinos por distintas fases al comenzar para que ya haya vida en la plaza.

- **De paso.** Cruza la plaza, deja una carta y sigue hasta el otro extremo.
- **De paseo.** Mira el escaparate, compra el periódico y se sienta a leer.
- **Con prisa.** Encadena dos recados por el camino más corto. Si hay cola, cambia de destino.

Variar los destinos y las pausas dentro de cada plan. Algunos vecinos deben completar tres recados seguidos, cambiar de idea o cruzar en diagonal. Si una conducta solo aparece en humanos, se convierte en una prueba infalible. Evitar también los giros y parones aleatorios sin motivo, que dificultan aprender a imitar a los vecinos.

### Controles compartidos

Humanos y vecinos usan el mismo movimiento, aceleración, giro, colisiones y animaciones. La cámara del humano puede mirar alrededor sin girar el cuerpo. Al pulsar interactuar, el mismo sistema alinea al personaje, lo coloca en la cola y ejecuta la acción. El humano puede salir moviéndose. Para disimular tras completar una tarea, la animación puede continuar hasta que decida irse.

### Cómo resolver el final

El equipo de las palomas gana en cuanto cae el último humano. Si se agota el tiempo, proponemos que el equipo humano gane si al menos un superviviente ha completado su lista. Si quedan supervivientes pero ninguno terminó, la ronda acaba en empate. Así, esconderse toda la partida impide una victoria de las palomas, pero no da la victoria a los humanos.

## Tres alternativas para la plaza

Son tres opciones para elegir un primer mapa. Todas usan una superficie de prueba de 100 × 70 m. La ruta azul enlaza quiosco, buzón y banco para comparar el mismo encargo en las tres. El escaparate puede sustituir cualquiera de esos destinos. El recorrido violeta es un ejemplo de rutina vecinal que también puede imitar un humano. Los colores y las trayectorias solo aparecen en los planos.

Las aberturas del perímetro sirven para que entren y salgan vecinos. Los edificios cierran el paso y las zonas rayadas permiten caminar bajo techo, interrumpen la visión desde arriba y bloquean picados. Una paloma que baje hasta la altura de un toldo aún puede mirar por los lados. Las flechas muestran ataques posibles contra un punto del recorrido, sin seguimiento automático.

### Perspectiva individual y cobertura

Cada jugador ve la partida desde su propio personaje. La vista cenital sirve para diseñar el nivel. La tercera persona es la hipótesis inicial y la cámara definitiva sigue abierta.

![Sección del mercado con las cámaras de ambos equipos y la línea de visión que bloquea el toldo](planos/mercado-corte.png)

Proponemos comprobar la marca desde los ojos de la paloma. Si el toldo corta esa línea, la señal queda inmóvil en la última posición visible durante tres segundos, aunque la cámara externa alcance a ver al peatón. Para el picado cuenta el volumen físico de la paloma. Repetir el mismo recorrido por el mercado con las tres configuraciones.

| Humanos | Palomas | Qué observar |
|---|---|---|
| Tercera persona | Tercera persona | Comprobar que la cámara se acerca al cuerpo al pasar bajo toldos o al posarse junto a una pared, sin atravesar el techo. |
| Tercera persona | Primera persona | Probar si la paloma puede juzgar la distancia de frenado y aterrizar en una cornisa sin perder de vista el cruce. |
| Primera persona | Primera persona | Comprobar que un humano mirando el escaparate oye el picado con tiempo para reaccionar, incluso sin ver la sombra. |

**El mismo quiosco desde cuatro cámaras.** Arriba se ve la cola desde el humano de chaqueta roja y abajo desde la paloma de la cornisa. La columna izquierda muestra la tercera persona y la derecha, la primera. Para comparar la configuración mixta, mirar arriba a la izquierda y abajo a la derecha.

![En primera persona el vecino de delante tapa parte del quiosco y la paloma pierde la referencia de la cornisa](estilos/camaras.png)

### A · La rotonda

![Plaza abierta con una fuente central, jardines en las esquinas y dos rutas que convergen junto al banco](planos/plaza-1.png)

El humano puede rodear la fuente por el norte para llegar antes al buzón o sumarse al paseo vecinal por el sur y dejar la carta para el final. Desde la cornisa este, la paloma tiene un picado limpio antes de que las rutas se mezclen. Si espera hasta el cruce, aumenta el riesgo de alcanzar a un inocente.

**Prueba.** Registrar cuántas bajas consigue la paloma sin cambiar de percha. Si domina el anillo desde un único punto, desplazar un toldo hacia el paseo.

### B · El mercado

![Seis grupos de puestos, un pasillo bajo el toldo norte y un cruce expuesto camino del banco](planos/plaza-2.png)

El humano bordea los puestos por debajo del toldo central norte. Puede salir hacia el buzón o quedarse mirando el género mientras pierde la marca. Desde el este, la paloma puede vigilar el cruce abierto, pero debe volver a identificar al peatón antes de lanzarse. Los vecinos que bajan al pasillo sur pasan junto al mismo banco.

**Prueba.** Medir cuánto dura la pérdida de contacto visual frente a los tres segundos de la marca. Probar primero este plano porque permite ajustar esa ventana moviendo los toldos sin cambiar los destinos. Comparar una paloma con varias vigilando salidas distintas.

#### El mercado desde cuatro cámaras

Quedan 2:14. El peatón de la chaqueta amarilla lleva una carta al buzón azul. Una vecina con la compra cruza el pasillo. El humano puede ajustar el paso al de ella para mezclarse con los demás o adelantarse y quedar expuesto. Desde arriba, la paloma tiene que decidir si sigue observando o se arriesga a alcanzar a la vecina.

Las imágenes son bocetos de cámara. La posición de los puestos y los peatones varía entre vistas. Para comparar los encuadres, toma como referencias el buzón, el banco y la torre del reloj.

| Humano · Primera persona | Humano · Tercera persona |
| --- | --- |
| ![Una mano sostiene el sobre frente al buzón azul mientras una vecina de rosa cruza el pasillo](mercado/humano-1p.png) | ![El peatón de chaqueta amarilla se acerca al buzón con la carta en la mano y una paloma en la farola](mercado/humano-3p.png) |
| El sobre recuerda el recado. Al mirar hacia el buzón, la paloma queda en el borde superior de la vista. | Se ven la postura del personaje y la distancia que lo separa de la vecina. ¿En qué momento conviene frenar? |

| Paloma · Primera persona | Paloma · Tercera persona |
| --- | --- |
| ![Visor con aumento de dos veces sobre el peatón de amarillo junto al buzón entre dos filas de toldos](mercado/paloma-1p.png) | ![Desde detrás de la paloma en vuelo se ve el pasillo abierto y a la vecina acercándose al recorrido del peatón](mercado/paloma-3p.png) |
| El visor permite comprobar si el peatón lleva una carta. Un vecino automático también puede enviarla. | Las alas ayudan a estimar el espacio entre toldos, pero ocultan parte del suelo cercano. Conviene comprobar que la trayectoria sigue libre antes del picado. |

### C · Las gemelas

![Dos patios separados por edificios y un jardín con un paso cubierto al norte y otro descubierto al sur](planos/plaza-3.png)

Tras echar la carta, el humano puede ir directamente al banco por el paso sur o regresar hacia el norte y mezclarse con los vecinos bajo la galería. Una paloma en la cornisa sur puede interceptar la salida rápida. Si el humano da el rodeo, tendrá que buscarlo en el otro patio o pedir ayuda.

**Prueba.** Comparar el tiempo que tarda una paloma sola en recuperar al sospechoso con el de dos palomas que se reparten los patios. Si dos pueden bloquear ambos pasos toda la ronda, ensanchar las salidas o añadir una tercera conexión.

## Opciones de estilo visual

Estos bocetos generados ilustran seis direcciones posibles. La elección sigue abierta. Para compararlas en Unity, usar la misma plaza, un esqueleto compartido para humanos y vecinos y las mismas animaciones de caminar, esperar y sentarse. Probar si desde una cornisa se puede seguir a alguien por su ropa y reconocer cuándo deja la cola sin que su aspecto revele quién lo controla.

### El quiosco en seis estilos

Las dos láminas muestran la misma cola en tercera persona. Cada estilo ocupa la misma posición en ambas. Los encuadres varían ligeramente entre bocetos.

**Desde el humano.** El jugador de chaqueta roja espera detrás del vecino de camiseta a rayas. ¿En qué estilos se distinguen mejor el periódico que entrega el vendedor y la paloma sobre el toldo?

![Seis vistas desde detrás del último cliente de la cola, con el banco y el buzón a la derecha](estilos/quiosco-humano.png)

**Desde la paloma.** En American Dream, busca al último cliente de la cola y después al otro peatón de chaqueta roja que cruza la plaza. Localiza a ambos en BIRDWATCH. ¿Qué rasgos permiten distinguirlos desde la cornisa cuando el visor elimina el color?

![Seis vistas desde detrás de la paloma posada en la cornisa, con la cola del quiosco a la izquierda](estilos/quiosco-paloma.png)

En **American Dream** y **Saturday Morning** se puede seguir la ropa por su color. En **BIRDWATCH** cobran más importancia las franjas y el contraste. **Operation Breadcrumb** delimita las siluetas con contornos, **Pigeon Street** exagera las proporciones y **Corporate America** acerca los tonos de los peatones a los del pavimento. Para comparar los estilos en movimiento, hacer que los dos peatones se crucen camino del buzón y comprobar si la paloma consigue seguir al que salió de la cola.

### American Dream · Plaza ochentera

![Humano de chaqueta roja esperando en el quiosco con el buzón y el banco a la vista](estilos/american-dream.png)

Las fachadas modulares, los peinados de una pieza y las prendas de colores planos permiten repetir modelos. Desde la cola, el jugador puede localizar su siguiente recado y vigilar a la paloma del tejado sin girar el cuerpo.

### BIRDWATCH · Vigilancia retro

![Visor verde de la paloma centrado en un hombre con maletín junto a la parada](estilos/birdwatch.png)

El visor monocromo podría activarse al acercar la vista. Probar si se consigue seguir al mismo peatón al perder el color de la ropa. La parada ilustra una posible ampliación de la plaza.

### Operation Breadcrumb · Cómic en 3D

![Paloma en vuelo sobre una plaza de colores cálidos con siluetas delineadas](estilos/operation-breadcrumb.png)

Los contornos finos y las sombras de bordes definidos separan a los vecinos del suelo. Comprobar si las alas tapan a quien cruza por debajo. El aviso «Esperar turno» corresponde al humano y se omitiría en esta vista.

### Pigeon Street · Figuras de juguete

![Vista desde detrás del banco con cinco palomas picoteando junto al quiosco](estilos/pigeon-street.png)

Las manos redondas permiten lanzar migas con un gesto de brazo sin animar los dedos. El recado ya está marcado en la lista privada. La jugadora puede seguir alimentando a la bandada para disimular.

### Corporate America · Plaza institucional

![Paloma posada ante edificios de oficinas con dos peatones de ropa similar cerca del buzón](estilos/corporate-america.png)

Las ventanas repetidas y la paleta apagada dan carácter a la plaza con pocas piezas. Desde la cornisa, intentar distinguir a dos vecinos vestidos igual por el recorrido que sigue cada uno.

### Saturday Morning · Color arcade

![Humano en chándal azul ante vecinos con cámaras y un ovni sobre el quiosco](estilos/saturday-morning.png)

Los bloques de color distinguen las prendas sin texturas complejas. La escena muestra la mejora opcional Proyecto Blue Beam. Para compartir la animación de sacar fotos, cada personaje debería orientarse hacia el ovni antes de levantar la cámara. En el boceto varios miran en otra dirección.

## Dos vías de desarrollo después del juego base

La partida base debe poder jugarse sin compras ni roles especiales. Una vez probada, hay dos vías independientes que también pueden combinarse. La decisión sigue abierta.

| Variante | Qué cambia para el jugador | Qué queremos comprobar |
|---|---|---|
| Base | Todos los miembros de cada equipo tienen las mismas capacidades. | ¿Los recados generan sospechas y persecuciones interesantes por sí solos? |
| Solo perks | Cada jugador elige en qué gastar su moneda para la siguiente ronda. | ¿Cambian las estrategias sin dar una ventaja acumulativa excesiva a quien ya gana? |
| Solo roles | El sorteo asigna especialidades gratuitas que duran toda la ronda. | ¿Aparecen nuevas formas de cooperar y engañar sin complicar el aprendizaje? |
| Roles y perks | Cada jugador decide cómo complementar la especialidad que le ha tocado. | ¿Hay varias compras útiles por rol o existe una combinación dominante? |

### Vía A · Perks temporales comprables

Probar compras en el lobby después del sorteo. Mantener dos monedas distintas y guardar el saldo de cada equipo por jugador entre rondas de la misma sesión. Las perks compradas caducan al acabar la ronda, incluso si no se usan.

Los humanos ganan chapas por recados. Las palomas ganan créditos de vigilancia por bajas correctas y tienen una tienda exclusiva inspirada en TTT. Como primera prueba, cada jugador puede equipar una mejora de un solo uso por ronda.

#### Humanos · Quiosco de prensa alternativa

| Perk | Efecto | Qué puede observar la paloma |
|---|---|---|
| Gorro de papel de aluminio | Durante 10 segundos, los escáneres no registran tu movimiento. | Sigues a la vista y el gorro brilla al sol. |
| Reptilianos | En una cabina, mudas de piel y sales con otra apariencia de vecino. | La cabina se ilumina durante el cambio. |
| Efecto Mandela | Al salir de un comercio, un doble automático sale detrás de ti y sigue una ruta distinta. | Ambos lleváis la misma ropa. Una pareja de palomas puede seguir las dos pistas. |
| Tierra plana | Entras por una alcantarilla y sales por la del borde opuesto del mapa. | La tapa de destino empieza a vibrar antes de que aparezcas. |

#### Palomas · Presupuesto clasificado

| Perk | Efecto | Cómo despistar al equipo de vigilancia |
|---|---|---|
| Chemtrails | Una estela revela durante unos segundos las huellas recientes de todos los peatones de una calle. | Camina con un grupo para mezclar los rastros. |
| MK-Ultra | Un altavoz ordena a los vecinos automáticos cercanos que miren hacia él tras una breve señal. | Imita la reacción al oír la señal. |
| Antena 5G | Las palomas reciben un aviso cuando alguien usa un objeto de la zona vigilada, incluidos los vecinos automáticos. | Espera a que haya cola para hacer el recado. |
| Proyecto Blue Beam | Un ovni holográfico hace que los vecinos automáticos saquen fotos. | Saca el móvil como ellos o aprovecha la multitud para escabullirte. |

Las acciones de mirar y sacar fotos deben estar disponibles para cualquier humano desde el inicio. Para probar con varias palomas, solo una puede activar un evento colectivo a la vez. La penalización por atacar a un inocente afecta únicamente a quien atacó.

### Vía B · Roles especiales para ambos equipos

Primero se sortean los equipos con el número de palomas elegido por el anfitrión. Después se reparten las especialidades dentro de cada equipo. Un rol ocupa una plaza normal, conserva el objetivo de su equipo y se vuelve a sortear en la siguiente ronda. Proponemos que cada equipo conozca sus propios roles y descubra los rivales por sus acciones.

| Equipo | Rol | Qué hace durante la ronda | Qué lo puede delatar o limitar |
|---|---|---|---|
| Humanos | Doble de acción | Puede imitar la rutina del vecino más cercano mientras lo sigue. | Tiene que romper la imitación para hacer recados. Dos vecinos moviéndose al unísono llaman la atención. |
| Humanos | Agente de correos | Puede intercambiar un recado pendiente con un compañero de mutuo acuerdo en un buzón. | Ambos deben visitar el mismo buzón, aunque pueden hacerlo en momentos distintos. |
| Humanos | Provocador | Puede iniciar una protesta que reúne a los vecinos y da cobertura a sus compañeros. | Es el primero en levantar la pancarta. Cada plaza admite una protesta por ronda. |
| Palomas | Analista de la CIA | Desde una antena puede revisar los últimos segundos de actividad de una cámara pública. | Mientras revisa la grabación no puede volar ni atacar. |
| Palomas | Infiltrada | En tierra puede plegar la antena y mezclarse con una bandada de palomas corrientes para vigilar de cerca. | Debe desplegar la antena antes de atacar y se oye el motor al arrancar. |
| Palomas | Controladora de tráfico | Puede cambiar los semáforos de un cruce para observar quién se salta el rojo. | El cambio es visible para todos y los humanos pueden esperar como cualquier vecino. |

En un lobby con una sola paloma, cualquiera de las tres especialidades debe permitirle investigar y atacar por su cuenta. Con varias, la analista puede revisar una grabación y avisar a la infiltrada de qué salida vigilar.

### Cómo probar ambas vías juntas

Probar cuatro partidas con el mismo grupo, mapa, duración y reparto numérico. Usar las cuatro variantes de la tabla y mantener el sorteo entre rondas. Para empezar, incluir un rol especial por equipo (agente de correos y controladora de tráfico) y una perk por equipo (efecto Mandela y MK-Ultra). Dar saldo suficiente para probarlas desde la primera partida con tienda.

En la variante combinada, por ejemplo, el agente de correos puede dejar un doble al salir del quiosco para despistar a la paloma que vigila el camino al buzón. La controladora puede cerrar el paso y observar cuál de los dos respeta el semáforo. El humano aún puede esperar en rojo y mantener el engaño.

## Qué observar al jugar

Al terminar, pedir a la paloma que explique qué la hizo atacar y a los humanos qué recado les obligó a arriesgarse. Si la pista decisiva fue un giro de la animación o una diferencia de velocidad, igualar esos movimientos antes de ajustar poderes. Si atacar al azar funciona, revisar el coste del fallo.
