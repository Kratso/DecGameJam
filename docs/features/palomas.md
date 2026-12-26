# Humanos vs. Palomas

Concepto elegido para December Jam · Título provisional

**Primera versión.** Un solo mapa, **El mercado**, con tres recados por humano y sin roles especiales ni compras. La primera prueba usa cámara individual en tercera persona para ambos equipos. El estilo y la cámara definitivos quedan abiertos.

[Ronda de ejemplo](#una-ronda-en-el-mercado) · [Toldos y cambio de ropa](#toldos-que-se-recogen-y-cambio-de-ropa) · [Número de vecinos](#número-de-vecinos) · [El cruce y el picado](#el-cruce-y-el-picado) · [Comparativa de cámaras](#el-mercado-desde-cuatro-cámaras) · [Seis estilos](#el-quiosco-en-seis-estilos)

## Plan de la fase 1 · Diseño jugable y visual

Kratso coordina la [issue #4](https://github.com/Kratso/DecGameJam/issues/4). La entrega incluye este documento y sus ilustraciones, sin dependencias de Unity ni cambios en recursos compartidos. Las expansiones quedan para después del juego base.

Para aceptar la fase, el equipo debe poder comparar ejemplos visuales de los comportamientos de humanos, vecinos y palomas y seguir una ronda en el plano de cada mapa propuesto. Al revisar, abrir el Markdown en GitHub, comprobar las imágenes y localizar un recado, una ruta de camuflaje y un punto de ataque. Ejecutar también `python tools/check_repository.py`.

## Plan de la fase 2 · Cobertura, ropa y vecinos

- **Responsable.** Kratso, en la [issue #4](https://github.com/Kratso/DecGameJam/issues/4). Parte de la fase 1 (PR #5) y solo cambia este documento. Sin recursos compartidos de Unity.
- **Decidido por Kratso.** Algo debe sacar a los humanos de los toldos y combinarse con una forma de cambiar de aspecto tras esquivar un picado. El número de vecinos tiene un mínimo y varía entre lobbies y durante la ronda. Debe haber tantos vecinos y tanto movimiento que sea difícil seguir todas las entradas y salidas. El anfitrión ajusta el límite de bajas inocentes.
- **Hipótesis para probar.** El mecanismo concreto de los toldos y los percheros, y todas las cifras.
- **Aceptación.** Se puede explicar cómo sale un humano de un toldo, cuándo le sirve cambiarse, cuántos vecinos puede haber y qué ocurre al alcanzar el límite de bajas. Ejecutar `python tools/check_repository.py` y seguir la ronda de ejemplo en el plano.

## Premisa

En los años 80, el gobierno de Reagan sustituyó las palomas por drones espía. Desde una cornisa, una de ellas acaba de ver a alguien esperar el autobús dos veces sin subirse. ¿Es un humano cumpliendo una tarea o un vecino con una rutina rara?

## Lobby y reparto de roles

Cada lobby admite hasta **12 jugadores**. Los vecinos automáticos no ocupan plazas. El anfitrión elige cuántas palomas habrá antes de empezar la ronda. Debe quedar al menos un jugador en cada equipo. Si alguien sale y la configuración deja de ser válida, el lobby pide al anfitrión que la ajuste antes del sorteo.

Al empezar cada ronda se sortean de nuevo los roles respetando la cantidad elegida. El resto de jugadores interpreta a vecinos de la plaza. Para probar el equilibrio, empezar con una paloma para 5 jugadores, dos para 8 y tres para 12. El anfitrión puede elegir otras proporciones.

El anfitrión también ajusta el **límite de bajas inocentes**, común a todas las palomas. Puede elegir un número o jugar sin límite. Valor inicial propuesto: una baja por humano al empezar, es decir, 4, 6 y 9 en los repartos anteriores. Todos ven el límite antes de empezar.

## La ronda

- **Humanos.** Cada uno recibe una lista de recados. Tiene que completarlos y seguir vivo cuando se acabe el tiempo. Terminar pronto le permite elegir dónde pasar desapercibido, pero sigue en peligro.
- **Palomas.** Observan desde el aire, identifican a los humanos por su comportamiento y deben eliminarlos a todos antes de que se agote el reloj. Cuando hay varias, pueden repartirse la vigilancia y marcar sospechosos para sus compañeras. Una marca solo indica una sospecha.

## Primera prueba propuesta

Una paloma, cuatro humanos y [entre 36 y 46 vecinos automáticos](#número-de-vecinos) en El mercado durante tres minutos, con un límite de cuatro bajas inocentes. Cada humano recibe tres recados aleatorios que puede completar en cualquier orden. Los vecinos usan los mismos recorridos, animaciones y puntos de interacción que los jugadores.

### Jugar como humano

En la primera prueba, muévete con WASD respecto a la cámara y usa el ratón para mirar alrededor sin girar al personaje. Pulsa E junto a un punto de interacción para incorporarte a la cola o iniciar el recado. Muévete para salir. Si interrumpes la acción antes de que cuente, tendrás que repetirla. Después de completarla puedes seguir actuando igual que los vecinos.

| Recado | Qué puede delatar al humano | Cómo disimular |
|---|---|---|
| Comprar el periódico | Ir directo al quiosco en cuanto empieza la ronda | Esperar en la cola y pararse a leer |
| Echar una carta | Cruzar la plaza en diagonal al quedar libre el buzón | Pasear bajo el toldo norte y acercarse con otro cliente |
| Dar de comer a las palomas | Abandonar el banco en cuanto cuenta la tarea | Quedarse sentado aunque el reloj apriete |
| Mirar el escaparate | Marcharse justo al cumplirse cuatro segundos | Esperar a que se mueva el grupo de al lado |
| Salir por una calle y volver | Ir directo a una abertura y regresar con la misma ropa | Salir detrás de un grupo y entrar sin prisa |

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

El reloj sigue corriendo. La inmovilización solo afecta a la responsable. Cada inocente muerto suma en un contador común visible para todos. Al alcanzar el límite del anfitrión, las palomas pierden la ronda. Con varias palomas, comprobar si aun así pueden alternarse para barrer la plaza.

**Prueba de equilibrio.** Jugar una ronda atacando al azar y otra siguiendo sospechosos, tanto con una paloma como con tres. Registrar bajas correctas, inocentes muertos, tiempo entre ataques y resultado. Con tres palomas y diez segundos de bloqueo individual, el equipo podría matar hasta unos dieciocho inocentes por minuto si ignoramos el tiempo de vuelo y el anfitrión juega sin límite. Comparar el límite propuesto con una ronda sin límite. Revisar también si la plaza pierde tanta población que los últimos humanos se quedan sin cobertura.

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

### Toldos que se recogen y cambio de ropa

Los toldos sirven para perder a la paloma y cambiarse, pero ninguno protege toda la ronda.

**Los toldos se turnan.** Hay cuatro abiertos y dos recogidos. Cada 20 segundos se recoge uno abierto y se despliega otro. Cinco segundos antes, el tendero gira la manivela y la lona tiembla, señales que perciben ambos equipos. El orden cambia en cada ronda. Los vecinos que estén debajo terminan lo que hacen, se van a otro punto o se quedan mirando el puesto al descubierto, así que salir no delata a nadie. En el plano, entre dos toldos contiguos hay unos 11 m al descubierto de este a oeste y unos 13 m de norte a sur.

**Los percheros están bajo techo.** Hay uno en los toldos noroeste, noreste y sur central. Con E, el peatón tarda tres segundos en cambiarse de chaqueta y gorro. Si se mueve antes, no cambia nada. Con el toldo recogido, su perchero no funciona. Cada humano puede usar cada perchero una vez por ronda.

- El nuevo conjunto siempre coincide con el de algún vecino presente. La complexión y la forma de andar no cambian. El periódico o la carta se guardan al cambiarse.
- Algunos vecinos también se cambian. Salir con otra ropa es una pista, no una prueba.
- La marca sigue sus reglas normales. Si ninguna paloma ve al peatón, desaparece a los tres segundos y no vuelve con la ropa nueva. Una paloma que baje a mirar por un lado puede ver el cambio y conservarla.

**Después de esquivar.** Un picado fallado deja a la paloma tres segundos sin atacar, aunque sigue mirando. El humano aprovecha para llegar a un toldo abierto con perchero, se cambia y sale con otros peatones. Si sale solo, la paloma puede deducir quién es. Si espera demasiado, el toldo se recoge.

| Qué probar | Si falla |
|---|---|
| Contar los segundos seguidos que pasa cada humano bajo techo y cuántos ganan saltando de un toldo a otro. | Dejar solo tres toldos abiertos o acortar el turno. |
| Comprobar cuántas veces la paloma recupera a quien se cambió. | Si es casi siempre, pasar más vecinos bajo los toldos con perchero. Si es casi nunca, quitar un perchero. |
| Comprobar si alguien usa los árboles como refugio fijo. | Permitir picados desde los lados de la copa. |

### Número de vecinos

La plaza debe tener tanta gente y tanto movimiento que seguir todas las entradas y salidas resulte difícil. El mínimo propuesto es de **20 vecinos más cuatro por cada humano que empieza la ronda**. El máximo suma otros diez. El mínimo no baja cuando muere un humano.

| Reparto | Mínimo | Máximo |
|---|---|---|
| 1 paloma y 4 humanos | 36 | 46 |
| 2 palomas y 6 humanos | 44 | 54 |
| 3 palomas y 9 humanos | 56 | 66 |

- **Entre lobbies.** Cada partida sortea su cantidad inicial dentro del rango.
- **Durante la ronda.** Cada 30 a 45 segundos se sortea una nueva cantidad. La plaza se llena o se vacía poco a poco por las aberturas del perímetro. Nadie aparece ni desaparece a la vista.
- **Tránsito constante.** Aunque el total no cambie, unos dos tercios de los vecinos están de paso y se quedan alrededor de 75 segundos. El resto permanece toda la ronda, para que quedarse no delate a los humanos. Entra alguien cada uno o dos segundos y sale otro a un ritmo parecido.
- **Varias aberturas a la vez.** Las entradas y salidas se reparten entre las cuatro aberturas, a menudo en grupos de dos o tres que se separan dentro. Algunos vecinos salen y vuelven con la misma ropa.
- **Tras una baja inocente.** Un sustituto se suma al tránsito. El total puede quedar un momento por debajo del mínimo mientras llega.
- **Información.** Nadie ve el número de vecinos, para que no se pueda deducir cuántos humanos quedan contando peatones.

**Por qué hace falta tanto tránsito.** Con el rango anterior, de 20 a 28 vecinos para cuatro humanos, entraba alguien cada diez segundos. Una paloma podía recordar a casi todos y descartarlos. Ahora entraría alguien cada dos. En una simulación de ataques al azar sin límite de bajas, si cada paloma recuerda a cuatro recién llegados, gana entre el 0,5 % y el 1,7 % de las rondas según el reparto. Si los recordara a todos, ganaría entre el 15 % y el 97 %. La cifra de cuatro es un supuesto y la simulación ignora los toldos, las esquivas y los cambios de ropa.

**Salir y volver.** Es uno de los recados. El humano sale por una abertura y vuelve por otra entre cinco y diez segundos después. Fuera no se le puede atacar, el regreso es automático y debe esperar 45 segundos para repetirlo. Si otro jugador ve la salida, da media vuelta y el recado no cuenta. Así, entrar en la plaza deja de demostrar nada. Confirmado el 26 de diciembre. Los tiempos son valores de partida. [Cómo funciona](mvp-b-shared-crowd.md).

**Qué probar.** Pedir a la paloma que señale a los peatones que ha visto entrar y comprobar cuántos acierta. Si acierta casi siempre, aumentar el tránsito antes que el total. Si pierde a su sospechoso aunque no se esconda, reducirlo. Medir también en Unity el rendimiento y la red con 66 vecinos y 12 jugadores antes de fijar el máximo.

### Rutinas de los vecinos

Cada vecino elige un plan corto, camina al siguiente punto, espera si está ocupado, interactúa y decide si continúa o se distrae. Al acabar, elige otro plan. Repartir a los vecinos por distintas fases al comenzar para que ya haya vida en la plaza.

- **De paso.** Cruza la plaza, deja una carta y sigue hasta el otro extremo.
- **De paseo.** Mira el escaparate, compra el periódico y se sienta a leer.
- **Con prisa.** Encadena dos recados por el camino más corto. Si hay cola, cambia de destino.

Variar los destinos y las pausas dentro de cada plan. Algunos vecinos deben completar tres recados seguidos, cambiar de idea o cruzar en diagonal. Si una conducta solo aparece en humanos, se convierte en una prueba infalible. Evitar también los giros y parones aleatorios sin motivo, que dificultan aprender a imitar a los vecinos.

### Controles compartidos

Humanos y vecinos usan la misma aceleración, giros, colisiones y animaciones. El mismo sistema los coloca en la cola y los alinea con cada objeto.

Cuando cae un inocente, los vecinos cercanos interrumpen su actividad, se alejan del impacto y se mezclan con otros peatones antes de retomar sus planes. El jugador decide si los imita. El [ejemplo del cruce](#el-cruce-y-el-picado) muestra cómo una reacción automática y una decisión del jugador pueden parecer iguales.

### Cómo resolver el final

El equipo de las palomas gana en cuanto cae el último humano y pierde en cuanto alcanza el límite de bajas inocentes. Decide lo que ocurra primero. Si se agota el tiempo, proponemos que el equipo humano gane si al menos un superviviente ha completado su lista. Si quedan supervivientes pero ninguno terminó, la ronda acaba en empate. Así, esconderse toda la partida impide una victoria de las palomas, pero no da la victoria a los humanos.

## Tres alternativas para la plaza

**Elegimos [El mercado](planos/plaza-2.png) para la primera versión.** En el mismo recorrido se pueden probar la pérdida de contacto bajo un toldo, la identificación entre vecinos y el picado en campo abierto. Mover los toldos permite ajustar la cobertura sin cambiar los recados. Con un solo mapa se pueden comparar las cámaras y el número de palomas manteniendo las mismas distancias. La rotonda y Las gemelas quedan como alternativas para estudiar, respectivamente, la vigilancia desde una sola percha y el reparto de zonas entre varias palomas.

Los tres planos usan una superficie de prueba de 100 × 70 m, con el norte arriba. La ruta azul enlaza quiosco (1), buzón (2) y banco (3). El escaparate (4) puede sustituir cualquiera de esos destinos. La ruta violeta discontinua muestra una rutina vecinal que también puede imitar un humano. Los colores y las trayectorias solo aparecen en los planos.

Las aberturas del perímetro sirven para que entren y salgan vecinos. Los edificios cierran el paso y las zonas rayadas permiten caminar bajo techo, interrumpen la visión desde arriba y bloquean picados. En El mercado, solo lo hacen mientras el toldo está abierto. Los planos los muestran todos abiertos. Una paloma que baje hasta la altura de un toldo aún puede mirar por los lados. Las flechas muestran ataques posibles contra un punto del recorrido, sin seguimiento automático.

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

**Ronda alternativa.** Tras comprar el periódico bajo el toldo oeste (1), el humano rodea la fuente por el norte y echa la carta (2). Desde la cornisa este, la paloma puede atacar al salir de la curva junto al jardín. Si espera, el humano se une a la ruta violeta que llega por el sur. Ya entre vecinos, da migas en el banco (3) durante cinco segundos y vuelve al paseo. Si sigue vivo al llegar a cero, gana su equipo.

**Prueba.** Registrar cuántas bajas consigue la paloma sin cambiar de percha. Si domina el anillo desde un único punto, desplazar un toldo hacia el paseo.

### B · El mercado

![Seis grupos de puestos, un pasillo bajo el toldo norte y un cruce expuesto camino del banco](planos/plaza-2.png)

#### Una ronda en el mercado

Abre el [plano del mercado](planos/plaza-2.png) y sigue la línea azul. Al humano de amarillo le han tocado periódico, carta y migas. Los tiempos indican cuánto queda de una ronda de ejemplo.

| Reloj | Humano y vecinos | Paloma |
|---|---|---|
| 03:00 | El humano espera turno en el quiosco (1), recibe el periódico y lo hojea antes de irse. | Desde la percha norte vigila el primer pasillo y marca al de amarillo cuando sale a la vista. |
| 02:34 | Gira al norte por el primer pasillo y luego al este bajo el toldo central de la fila norte. Se detiene a mirar un puesto. | La marca queda en la entrada hasta que el reloj indica 02:31. La paloma despega para buscarlo por el otro lado. |
| 02:14 | Sale hacia el buzón (2), deja pasar a la vecina de rosa y echa la carta. Solo él ve que lleva dos recados. | Ve el sobre, una pista que también podría darle un vecino. Se posa en la cornisa este para vigilar el camino al banco. |
| 01:54 | Del buzón baja hacia el sur entre el toldo central y el de la derecha. Frena junto a la vecina antes del cruce abierto. | Ya se ha lanzado hacia la punta de la flecha roja. Un tercer peatón entra en la trayectoria. |
| 01:53 | Cae el vecino de azul. El humano y la vecina se separan con la multitud. | Regresa a una cornisa. Puede observar y marcar. Recupera el vuelo y el ataque cuando quedan 01:43. |
| 01:46 | El humano llega al toldo sur central, se cambia la chaqueta amarilla por una verde en el perchero y espera a que salga otro cliente. | Desde la cornisa ve entrar a alguien de amarillo. Cuando salen dos clientes, ninguno lleva esa chaqueta. |
| 01:20 | El humano, ahora de verde, vuelve al pasillo y se sienta en el banco (3), al sur del cruce. Da migas cinco segundos y se queda a leer. | Puede volver a atacar, pero ve a un lector más y sigue a otro sospechoso. |
| 00:00 | El humano que empezó de amarillo sigue vivo con los tres recados hechos. Gana el equipo humano. | Haber marcado al superviviente no cuenta como eliminación. |

**Prueba.** Medir cuánto dura la pérdida de contacto bajo el toldo frente a los tres segundos de la marca. Comparar una paloma con varias vigilando salidas distintas.

#### El mercado desde cuatro cámaras

Quedan 2:14. El peatón de la chaqueta amarilla lleva una carta al buzón azul. Una vecina con la compra cruza el pasillo. El humano puede ajustar el paso al de ella para mezclarse con los demás o adelantarse y quedar expuesto. Desde arriba, la paloma tiene que decidir si sigue observando o se arriesga a alcanzar a la vecina.

Las imágenes son bocetos de cámara. La posición de los puestos y los peatones varía entre vistas. Para comparar los encuadres, toma como referencias el buzón y la torre del reloj. El banco junto al buzón es decorativo en estos bocetos. Para seguir el recado de las migas, usa el banco (3) del plano.

| Humano · Primera persona | Humano · Tercera persona |
| --- | --- |
| ![Una mano sostiene el sobre frente al buzón azul mientras una vecina de rosa cruza el pasillo](mercado/humano-1p.png) | ![El peatón de chaqueta amarilla se acerca al buzón con la carta en la mano y una paloma en la farola](mercado/humano-3p.png) |
| El sobre recuerda el recado. Al mirar hacia el buzón, la paloma queda en el borde superior de la vista. | Se ven la postura del personaje y la distancia que lo separa de la vecina. ¿En qué momento conviene frenar? |

| Paloma · Primera persona | Paloma · Tercera persona |
| --- | --- |
| ![Visor con aumento de dos veces sobre el peatón de amarillo junto al buzón entre dos filas de toldos](mercado/paloma-1p.png) | ![Desde detrás de la paloma en vuelo se ve el pasillo abierto y a la vecina acercándose al recorrido del peatón](mercado/paloma-3p.png) |
| El visor permite comprobar si el peatón lleva una carta. Un vecino automático también puede enviarla. | Las alas ayudan a estimar el espacio entre toldos, pero ocultan parte del suelo cercano. Conviene comprobar que la trayectoria sigue libre antes del picado. |

#### El cruce y el picado

En el [plano](planos/plaza-2.png), busca el giro de la línea violeta justo a la derecha de la flecha roja. El vecino de azul llega desde el este. En vez de girar directamente hacia el banco, se abre unos pasos para pasar por delante del grupo. Ese pequeño desvío lo coloca en el punto al que ya se dirige la paloma.

| 01:54 · Pausa ante el cruce | 01:54 · Picado desde el este |
|---|---|
| ![El humano de amarillo y la vecina de rosa se detienen mientras un vecino de azul pasa por delante](mercado/pausa.png) | ![La paloma desciende hacia el círculo del suelo donde acaba de entrar el vecino de azul](mercado/picado.png) |
| El vecino de azul se cruza. La vecina de rosa cede el paso y el humano decide hacer lo mismo al oír el aleteo. Desde arriba se ven dos peatones quietos. | La paloma anticipó que el de amarillo seguiría recto. El círculo señala el impacto previsto en el suelo. Tras soltar el botón ya no puede corregir el rumbo. |

| 01:53 · Huida tras la baja | 01:50 · Bloqueo en la cornisa |
|---|---|
| ![Quedan plumas en el cruce. El humano huye hacia las manzanas y la vecina hacia las naranjas](mercado/huida.png) | ![La paloma observa la dispersión desde la cornisa. Quedan siete segundos de bloqueo y la opción de marcar sigue disponible](mercado/bloqueo.png) |
| La paloma alcanza primero al vecino de azul. La vecina interrumpe su paseo y huye. El humano imita su reacción por el otro lado para confundirse con el grupo. | Han pasado tres de los diez segundos de penalización. El reloj de ronda sigue bajando. Si hubiera otra paloma, podría perseguir al grupo mientras su compañera marca. |

### C · Las gemelas

![Dos patios separados por edificios y un jardín con un paso cubierto al norte y otro descubierto al sur](planos/plaza-3.png)

**Ronda alternativa.** El humano compra el periódico (1), cruza la ruta violeta junto a la fuente y echa la carta (2). La línea azul toma el paso sur, cuya salida vigila la paloma desde la cornisa sur. Al verla, el humano vuelve al cruce y se une a los vecinos bajo la galería norte. Sale al patio este, da migas en el banco (3) durante cinco segundos y vuelve con el grupo. Si la paloma lo pierde hasta que acaba el tiempo, gana el equipo humano.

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
| Reptilianos | En una cabina, mudas de piel y sales con otra apariencia de vecino. Revisar qué aporta frente a los percheros del juego base. | La cabina se ilumina durante el cambio. |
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

## Propuestas sin decidir

Salen de la revisión de mecánicas y no forman parte de las reglas.

- Salir por una abertura tras acabar los recados, o recibir recados nuevos, para que el final de la ronda tenga objetivo.
- Hacer que algunos vecinos también reaccionen al aleteo, para que una paloma no descubra humanos fingiendo picados.
- Añadir un segundo buzón y un segundo banco, o adelantar la fuente. Con tres recados de cuatro puntos, todo humano pasa por el buzón o por el banco.
- Dar algo que hacer a los humanos eliminados, como observar o controlar a un vecino sin poder ayudar a su equipo.

## Qué observar al jugar

Al terminar, pedir a la paloma que explique qué la hizo atacar y a los humanos qué recado les obligó a arriesgarse. Si la pista decisiva fue un giro de la animación o una diferencia de velocidad, igualar esos movimientos antes de ajustar poderes. Si atacar al azar funciona, revisar el coste del fallo.
