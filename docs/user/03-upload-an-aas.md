# Upload an AAS

1. Choose the element. Without an AAS the box `Verwaltungsschale hochladen` is shown; with one, click
   `+ AAS hinzufügen` (`Fertig` hides the box again).
2. Drag the `.aasx` onto `Datei hierher ziehen oder …`, or click `Datei auswählen`.
3. Wait for the result:

| Message | Meaning |
| --- | --- |
| `AAS angelegt` | The AAS was new; it is now stored in BaSyx and linked to the element. |
| `AAS aktualisiert` | The AAS existed (same AAS id); its content was replaced by the new file. |
| `AAS verknüpft` | The AAS existed with the same content and is now linked to this element as well. |
| `Keine Änderung` | The same file was already attached to this element; nothing changed. |
| `Fehler beim Hochladen` | The file is no valid `.aasx`, the target is not an element, a grant is missing, or BaSyx or the platform was not reachable. |

Tree and lists refresh once the platform has confirmed the link, usually within a second. Uploading a
file again is safe: only what differs is changed.

An element can carry several AAS, e.g. a door with door leaf, door closer and lock cylinder: each upload
of another AAS id adds one.
