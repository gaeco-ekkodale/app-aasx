# Choose an element

1. Pick a building in `– Gebäude wählen –`. Buildings with an IFC model come first; the app remembers
   the last one.
2. Find the element:
   - **Structure**: storey → space → element type (`Türen`, `Fenster`, `Wände`, …) → element. Each node
     shows how many elements it holds and an `AAS` badge when some have one. `Mit AAS (…)` reduces the
     tree to the elements with an AAS.
   - **Search** (`Bauteil suchen (Name, Klasse, GlobalId)…`): from two characters on, by name, IFC
     class (e.g. `IfcDoor`) or IFC GlobalId. `In allen Gebäuden suchen` also finds elements outside the
     building's IFC model.
3. Click the element. The right side shows its name, type, location and the AAS already attached;
   `Technische Details` shows the name in the model, IFC class, `IFC GlobalId` and node id.

Element names come from the authoring tool; the app drops the trailing element id
(`TU DF 1 - Haustüre:DL - 900 x 2175:2449829` → `TU DF 1 - Haustüre · DL - 900 x 2175`) and adds it
(`#2449829`) only where elements would look alike. An AAS can be attached to an element (door, window,
luminaire, …), not to a building, storey or space.

The selected element is the selection of the PluginHost: the viewers in its viewer bar follow it, and
the page address carries it (`?node=…`, next to `?building=…`), so a link to an element can be shared.
