@tool
extends EditorPlugin

# Das Spiel liest Klänge und Musik selbst als Ogg-Dateien, Godot liest die Ordner nicht ein (.gdignore). Deshalb nimmt der Export sie auch
# mit include_filter nicht mit; hier kommen sie so, wie sie sind, unter demselben res://-Pfad ins PCK.

class SoundFilesExport extends EditorExportPlugin:
	func _get_name() -> String:
		return "Klangdateien"

	func _export_begin(_features: PackedStringArray, _is_debug: bool, _path: String, _flags: int) -> void:
		for folder: String in ["res://sounds", "res://music"]:
			for file in DirAccess.get_files_at(folder):
				if file.ends_with(".ogg"):
					add_file(folder.path_join(file), FileAccess.get_file_as_bytes(folder.path_join(file)), false)

var _export := SoundFilesExport.new()

func _enter_tree() -> void:
	add_export_plugin(_export)

func _exit_tree() -> void:
	remove_export_plugin(_export)
