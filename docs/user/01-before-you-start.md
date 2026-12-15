# Before you start

- A use case assigned to the app contains at least one building with an IFC model. With several
  assigned use cases, choose one in the header of the app (**Use Case**); uploads and removals go to it.
- You have the role `user` of `app-aasx` to open the app. To upload and remove an AAS you also need the
  role `admin` and Write on `AAS Resource` in the use case; without them the app is read-only and says
  what is missing.
- An `.aasx` file in AAS version 3.0. Test files: `testdata/aasx/` in this repository.

While the setup is incomplete the app shows the view **Einrichtung** with what the administrator still
has to grant (see [Setting it up](08-setting-it-up.md)).

## The page

Open **AAS Check-in** in the menu (route `/aasx`):

- **Header**: the building picker (`Gebäude`).
- **Left**: search, the filter `Alle (…)` / `Mit AAS (…)` and the building structure.
- **Right**: the selected element with its AAS; documents open in the viewer bar next to it.

Below 768 px the areas are stacked: structure on top, element below, document at the end.
