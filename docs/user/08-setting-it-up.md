# Setting it up

The app creates neither use cases nor rights. An administrator gives them:

- **Use cases**: assign the app (`app-aasx`) one or more use cases in Platform Config. A use case
  assigned later shows within about 30 seconds; one withdrawn from the app disappears at once, its AAS
  links are kept.
- **Rights of the use case** (Access rights), for the user groups that work with AASX:

  | Classification | Properties | Right |
  | --- | --- | --- |
  | `AAS Resource` (`mont#AASResource`) | `aasId`, `globalAssetId`, `idShort`, `aasEndpoint`, `contentHash`, `Name` | Write |
  | IBPDI `Building` | `Name` | Read |
  | `IfcProject`, `IfcSite`, `IfcBuilding`, `IfcBuildingStorey`, `IfcSpace` | `Name` | Read |
  | the element classes that may carry an AAS (`IfcDoor`, `IfcWindow`, …) | `Name`, `GlobalId` | Read |

- **Roles of `app-aasx`**: `user` opens the app and the viewer and reads AAS (also in BaSyx); `admin`
  uploads and removes AAS. The group `Admin` has both.

The view **Einrichtung** (`GET /api/setup`) checks the assigned use case, the published model
`mont-aas`, Write on `AAS Resource` and Read on the structure and the elements, and tells each user
what they lack for uploading.
