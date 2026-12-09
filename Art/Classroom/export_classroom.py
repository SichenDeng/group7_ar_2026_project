"""Run with Blender in background from the Unity project directory."""
from pathlib import Path
import sys

import bpy

project = Path(sys.argv[-1])
source = project / "Art" / "Classroom" / "Classroom.blend"
output = project / "Assets" / "_Project" / "Resources" / "Classroom.fbx"
bpy.ops.wm.open_mainfile(filepath=str(source))

anchors = bpy.data.collections.get("Unity anchors")
if anchors is None:
    anchors = bpy.data.collections.new("Unity anchors")
    bpy.context.scene.collection.children.link(anchors)

locations = {
    "RoomInteriorMin": (-3.80, -3.90, 0.0),
    "RoomInteriorMax": (3.80, 3.01, 3.115),
    "RoomForward": (0.0, 2.89, 0.0),
    "RoomUp": (0.0, 0.0, 1.0),
    "RoomCenter": (0.0, 0.0, 0.0),
    "PlayerStart": (0.0, 0.35, 1.60),
    "FormulaPanelAnchor": (-1.02, 1.61, 1.32),
    "SurfaceAnchor": (0.93, 2.15, 1.51),
}

for name, location in locations.items():
    anchor = anchors.objects.get(name)
    if anchor is None:
        anchor = bpy.data.objects.new(name, None)
        anchors.objects.link(anchor)
    anchor.location = location
    anchor.empty_display_size = 0.07

bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(source))

# Batch dense static scenery by material in the FBX. The saved Blender file
# retains its original object hierarchy and editable individual tiles and trees.
for collection_name in ("Architecture", "Window view"):
    groups = {}
    for obj in bpy.data.collections[collection_name].all_objects:
        if obj.type == "MESH" and not obj.modifiers and len(obj.material_slots) == 1:
            groups.setdefault(obj.material_slots[0].material.name, []).append(obj)

    for material_name, objects in groups.items():
        if len(objects) < 2:
            continue
        bpy.ops.object.select_all(action="DESELECT")
        for obj in objects:
            obj.select_set(True)
        combined = objects[0]
        bpy.context.view_layer.objects.active = combined
        bpy.ops.object.join()
        combined.name = f"{collection_name} - {material_name}"
bpy.ops.object.select_all(action="DESELECT")
for collection in ("Architecture", "Whiteboard", "Marker", "Furniture", "Window view", "Unity anchors"):
    for obj in bpy.data.collections[collection].all_objects:
        if obj.type in {"EMPTY", "MESH"}:
            obj.select_set(True)

bpy.ops.export_scene.fbx(
    filepath=str(output),
    use_selection=True,
    object_types={"EMPTY", "MESH"},
    apply_unit_scale=True,
    apply_scale_options="FBX_SCALE_UNITS",
    bake_anim=False,
    axis_forward="-Z",
    axis_up="Y",
)
