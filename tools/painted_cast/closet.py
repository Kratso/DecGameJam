"""An editable, script-free fitting room. Pick a look using Blender's View Layers."""

import sys
from pathlib import Path

import bpy

sys.path.insert(0, str(Path(__file__).resolve().parent))
from build import CAST_NAMES, material, pose, read_rig, save_master
from people import human

PILOTS = [
    "Alba_Track",
    "Alba_TrackStraw",
    "Alba_SailCap",
    "Bruno_Track",
    "Bruno_Sail",
    "Bruno_TrackStraw",
    "Bruno_SailCap",
]
ALTERNATES = [
    "Dani_Sail",
    "Hugo_Track",
    "Ines_Sail",
    "Iris_Track",
    "Lena_TrackStraw",
    "Leo_Sail",
    "Nico_Track",
    "Paco_SailCap",
    "Rosa_TrackStraw",
    "Violeta_Track",
]


def collection(name, parent):
    coll = bpy.data.collections.new(name)
    parent.children.link(coll)
    return coll


def belongs(title):
    group = title.split(" ")[0]
    if group in ("Face", "Dowel", "Hand"):
        return "01 · Cuerpo"
    if group in ("Leg", "Hips", "Bermuda"):
        return "02 · Pantalón"
    if group in ("Footwear", "Sock"):
        return "03 · Calzado"
    if group in ("Sleeve", "Forearm", "Torso", "Garment", "Closures"):
        return "04 · Ropa"
    if group in ("Hair", "Headwear"):
        return "05 · Pelo y tocado"
    return "06 · Complementos"


def build_closet(output):
    rig = read_rig(False)
    mat = material()
    scene = bpy.context.scene
    cache = {}
    rooms = []
    for index, name in enumerate([*CAST_NAMES, "Base", *PILOTS, *ALTERNATES], 1):
        figure = human(name, 0, True, rig)
        label = f"{index:02} · {name.replace('_', ' · ')}"
        look = collection(label, scene.collection)
        rooms.append(look)
        bins = {}
        for title, part in figure.pieces.items():
            group = belongs(title)
            if group not in bins:
                bins[group] = collection(f"{group} · {name}", look)
            # Link identical geometry across looks including its vertex colours and bindings.
            key = (
                title,
                tuple(part.vertices),
                tuple(part.faces),
                tuple(part.paint),
                tuple(part.skin),
                tuple(part.coords),
            )
            if key not in cache:
                obj = part.object(f"{title} · {name}", mat, rig)
                bpy.context.collection.objects.unlink(obj)
                cache[key] = obj
            bins[group].objects.link(cache[key])
        print(label, len(figure.pieces), "parts", flush=True)
    del cache
    pose(rig, False, "idle")
    for index, room in enumerate(rooms):
        layer = scene.view_layers.new(room.name) if index else scene.view_layers[0]
        layer.name = room.name
        layer.use = index == 0
        for other in rooms:
            layer.layer_collection.children[other.name].exclude = other != room
        rig.hide_set(True, view_layer=layer)
    scene["Uso"] = "Selecciona un conjunto en la lista de capas de vista, arriba a la derecha."
    note = bpy.data.texts.new("LEEME · Armario")
    note.write(
        "El mercado  /  Armario de los vecinos\n\n"
        "Elige una capa de vista en la esquina superior derecha.\n"
        "01–12 son las doce identidades, 13 es la base y 14–30 son pruebas de vestuario.\n"
        "Sail = blusa y canotier · SailCap = blusa y gorra\n"
        "Track = chaqueta y gorra · TrackStraw = chaqueta y canotier\n\n"
        "Cada look agrupa cuerpo, pantalón, calzado, ropa, pelo y accesorios.\n"
        "Las piezas idénticas se comparten entre capas de vista y usan el mismo esqueleto.\n"
        "Para retocar un solo personaje de forma independiente, abre su .blend individual.\n"
        "Para ver el esqueleto, activa las superposiciones y usa Alt+H en la vista 3D.\n"
    )
    save_master(output / "Taller" / "Armario.blend", rig, False)


if __name__ == "__main__":
    build_closet(Path(sys.argv[sys.argv.index("--") + 1]))
