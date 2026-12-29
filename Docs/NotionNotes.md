# Memética — Notas migradas de Notion

Origen: base "Game Ideas" de Notion. La página **To Do** es de marzo de 2024, de antes del rework de oct/nov 2026.

**Leyenda:** ✅ hecho · 🔀 superado por el rework · ⬜ pendiente o sin verificar

## Itch.io
- ✅ Bajar los screenshots a 4 o 5
- ⬜ Muy pesado (unos 400 MB). Revisar el peso de la build nueva; la WebGL de itch probablemente ya lo resolvió.

## Juego
- 🔀 Opción de reiniciar. El rework agregó la pantalla final, el respawn y el menú del SO. Confirmar que exista "reiniciar" en la pausa.
- ⬜ Pisos y esferas con colliders mal puestos (a veces las esferas se hunden en el piso). Revisar en OriginalGame.
- 🔀 Las imágenes de los orbes vuelven a 0 al recorrer el arreglo: había que mostrar que los orbes cambian sin cambiar de significado, como algo inestable. El sistema MemeWindow/MemeData reemplazó esto en Game, pero en OriginalGame quizás siga igual.
- ✅ "El eje memes no debería ser memes": lo cambiaste en el rework (fallback v1).
- ⬜ Obelisco demasiado blanco por el shader

## Otras páginas de Memética fuera de "Game Ideas"
Están en la base **"Tareas / Lista de Tareas"** de Notion y no se migraron:
- "Limpiar Código Memetica" (2022)
- "Memetica UI/HUD" (2023)
- "Behance" y "Perfil de Github"
