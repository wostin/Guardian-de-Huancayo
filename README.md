# Guardián de Huancayo

Videojuego educativo 3D en **Unity 6 (URP)** sobre la segregación de residuos sólidos en Huancayo, Perú.
Alineado al **ODS 11 · Ciudades y Comunidades Sostenibles**.

> Curso: Desarrollo de Videojuegos · Universidad Continental · Prof. Guillermo Peña García
> Desarrollado por: **Jhovani Jumpa Fierro**, estudiante de la Universidad Continental

## De qué trata
La ciudad se llena de basura y el río Shullcas se contamina. El **Guardián** recoge los residuos y los lleva al contenedor de su color, según la **NTP 900.058:2019**, antes de que la contaminación llegue al 100 %. Lo que no recoges en la Plaza y el Mercado baja por el río y te espera en la Ribera.

El juego usa el código de colores de la norma para el **ámbito no municipal** (puntos de acopio por material). En el ámbito municipal la norma usa 4 colores: verde para aprovechables, marrón para orgánicos, negro para no aprovechables y rojo para peligrosos.

| Color | Residuo |
|---|---|
| Blanco | Plástico |
| Plomo | Vidrio |
| Azul | Papel y cartón |
| Amarillo | Metales |
| Marrón | Orgánicos |

## Zonas
Cada zona tiene una regla propia:
1. **Plaza Constitución**: hay vecinos que botan basura. Si los alcanzas a tiempo, los convences y dejan de ensuciar.
2. **Mercado Mayorista El Tambo**: los orgánicos se pudren en 25 s, atraen moscas y ensucian el doble.
3. **Ribera del Shullcas**: lo que no sacas del agua se va al Mantaro. Además aparece lo que dejaste en las zonas anteriores.

Solo se pierde si la contaminación llega al 100 %. Si se acaba el tiempo, termina la jornada y pasas si reciclaste al menos la mitad.

## Enemigos
| Enemigo | Mecánica | Cómo se vence |
|---|---|---|
| Vizcacha basurera (modelo 3D) | Te persigue y te roba un residuo de la mochila | Saltar cerca (+10) o correr |
| Humo Tóxico | Te frena y sube la contaminación | Segregar bien cerca (+15) |
| Rey Basurón (jefe, personaje Mixamo animado) | Lanza bolsas (sombra roja de aviso), da pisotones y, furioso, llama a dos vizcachas | Cada residuo bien segregado le quita vida (+150) |
| Tránsito | Autos y camiones con cuerpo sólido que frenan ante otros vehículos; si te golpean pierdes una vida | Cruzar por el crucero |

## Controles
| PC | Celular | Acción |
|---|---|---|
| W A S D | Joystick izquierdo | Mover |
| Shift | CORRER / joystick al borde | Correr |
| Espacio | SALTAR | Saltar / espantar vizcachas |
| F | — | Lanzar el residuo al tacho (desde más de 5 m: ¡Triple!) |
| Mouse | Arrastrar a la derecha | Mirar |
| 1 · 2 · 3 · V | CÁM | Cámara 1ª persona · aérea · 3ª persona |
| G | — | Flechas guía |
| TAB | MAPA | Mapa grande |
| F8 | — | Flujo de señal de audio |
| Inicio (Home) | — | Piloto automático para grabar la demo |
| Insert | — | Fotos del paisaje en `Capturas_Juego` |
| ESC / P | II | Pausa y mezclador |
| F4 | — | Noche forzada (para mostrar las farolas) |
| F10 (en el menú) | — | Reiniciar la prueba inicial y final |

## Sistemas técnicos
- Cámaras en 1ª persona, aérea y 3ª persona, con sacudida y FOV dinámico.
- Flechas guía 3D hacia la basura, el contenedor y el punto de acopio.
- IA de tráfico con *pure pursuit*, frenado progresivo y semáforos.
- Iluminación URP con sombras suaves, luz de relleno y post-proceso (la ciudad pierde color con la contaminación).
- VFX de retroalimentación: chispas, confeti, humo, polvo y fuegos artificiales.
- Flujo de señal de audio por buses (Música, Ambiente, Efectos 3D, Interfaz) → Master, con *ducking* y pasa-bajos en pausa.
- Controles táctiles para celular (versión Web).
- Eventos de gameplay con patrón Observer (`GuardianEventos`).
- Farolas con Spot Light y foco emisivo; 8 luces reales se reparten entre las farolas cercanas. Cada jornada termina en atardecer.
- Limpio y seco: algunos plásticos, vidrios y metales llegan sucios y hay que enjuagarlos antes de recogerlos.
- Cadena de depósitos con bonus, pregunta rápida adaptativa, prueba inicial y final, reputación por zona, misiones diarias y medallas.

## Novedades de diciembre 2026
- Valle del Mantaro en 3D: los cerros geométricos se cambiaron por un terreno de Unity que se arma al iniciar, con el relieve real del nevado Huaytapallana (modelo de elevación de AWS Terrain Tiles) orientado al noreste.
- Texturas, rocas escaneadas y cielo HDR de Poly Haven, con el sol alineado al cielo. Chacras alrededor de la ciudad y río Shullcas con meandros fuera de la ciudad.
- Pasto 3D dibujado con GPU instancing, con menos distancia en WebGL para no bajar los FPS.
- Lluvia en todo el mapa y sonido del valle: puna, río Shullcas y cóndor.
- Lanzar al tacho: al recoger se muestra el color del contenedor; cerca del correcto se dibuja la trayectoria y con F se lanza.
- Enemigos 3D: vizcacha de Sketchfab en lugar de la rata de cubos y Rey Basurón con modelo Mixamo, residuos encima y la habilidad "Llamado de la basura".
- Vehículos y edificios con colisión: los carros ya no se atraviesan ni atraviesan al jugador, y se quitaron las mototaxis hechas con primitivas.
- Corrección: la vizcacha salía gigante en WebGL porque el modelo se colocaba durante la animación de aparición. Ahora se coloca al terminarla y se revisa su tamaño.
- Se cargan modelos .glb con glTFast (`com.unity.cloud.gltfast`).

## Qué hay en este repositorio
Solo lo que el juego necesita para abrir y jugar:
- `Assets/Guardian/`: todo el código propio (Scripts y Editor), materiales, imágenes y documentación.
- `Assets/SimplePoly City - Low Poly Assets/Demo/`: la escena principal del juego.
- Los modelos, texturas, materiales y sonidos de los packs gratuitos de la Asset Store **que la escena usa** (lo que no se usa no se sube).
- `ProjectSettings/` y `Packages/`: configuración del proyecto (Unity 6, URP, Input System).

## Cómo abrirlo
1. Clonar el repositorio (o *Code → Download ZIP*) y abrir la carpeta con Unity **6000.5.9f1** o superior desde Unity Hub (*Add project from disk*).
2. Abrir la escena `Assets/SimplePoly City - Low Poly Assets/Demo/SimplePoly City - Low Poly Assets_Demo Scene` y darle Play.

Para jugarlo sin instalar nada, usar el enlace de Unity Play.

## Enlaces
- Juego en Unity Play: https://play.unity.com/en/games/bd04d41e-4cbe-49ff-bf42-34dccacedfae/juego-recolectarbasura
- GDD (Figma): https://www.figma.com/board/XIkfIrOq7KCNgzkTYcYlle/Template-GDD-for-Universidad-Continental-students--Community-?node-id=0-1&t=sAIb7cTzDZcCWVLt-0
- Trello: https://trello.com/b/51Uq8dkm/%F0%9F%97%BA%EF%B8%8F-exploracion-y-reciclaje-en-huancayo
- Video en YouTube: https://youtu.be/VoRF_G3JvbE

## Prueba automática
Con el juego en Play, pulsar **F1 en el menú** (solo en el editor o en builds de desarrollo). La prueba juega la Plaza y el Mercado dejando basura sin recoger, entra a la Ribera y prueba enjuagar y recoger un residuo sucio. El resultado sale en pantalla y en `Logs/pruebas.txt`.

Resultado del 18/11/2026 (también prueba al Rey Basurón):
```
Ribera: deuda 8, aparecieron 8 residuos del río -> OK
Basura_z2_26 (VIDRIO): bloqueado al inicio, enjuagado a los 2,1 s -> OK
Recogido después de enjuagar: mochila 0 -> 1 -> OK
Bolsa del jefe: residuos para recoger 0 -> 2 -> OK
Jefe derrotado: True
Pantalla de victoria: estado Ganado -> OK
```
Si se agrega una mecánica nueva, conviene sumarla a esta prueba. Las pruebas deben cerrar los diálogos antes de mover al jugador, porque un diálogo pausa el juego.

## Pendiente
- Arquitectura de Huancayo: casas de ladrillo, toldos y cables.
- Audio grabado en la ciudad (mercado, combis, río).
- Pasar el HUD de OnGUI a uGUI.
- Contenedores rojo (peligrosos) y negro (no aprovechables).
- Ordenanzas al inicio del día y mejoras permanentes del Guardián.

## Créditos de assets
El código de `Assets/Guardian/` es propio. Los demás assets son de terceros, en su mayoría packs gratuitos de la Unity Asset Store, y siguen la licencia de su autor:
Poly Haven (CC0: texturas, rocas, pasto y cielo HDR), Sketchfab (vizcacha y residuos), Mixamo (personaje y animaciones del jefe), AWS Terrain Tiles (relieve), SimplePoly City, DenysAlmaral, Church 3D, FREE Food Pack, Lowpoly Forest Pack, Hill Rock Mountain Terrain, FreeMountain, Modular Fence Kit, AQUAS-Lite, Game Buffs, Hash Game Studios, RayznGames, YelScryptFireStudio, AkdumanDev, Free Ambient Instrumental Music, Car Engine Sound - i6 German Free, The Sound Guild Footsteps Vol. 02.

## Licencia
El código propio (`Assets/Guardian/`) se publica con licencia MIT (ver `LICENSE`). Los assets de terceros no están cubiertos por esa licencia.
