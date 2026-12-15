# Remove a wrongly attached AAS

1. Open the element.
2. On the card of the AAS click `⋯` → `Vom Bauteil entfernen…`.
3. Confirm with `Entfernen` (`Abbrechen` or Escape keeps the AAS).

The link to this element is removed. If the AAS is linked to no other element, it is also removed from
the graph and, once the platform has applied the removal, from BaSyx. Until then the AAS shows
`Entfernen ausstehend`; if it stays that way, the platform rejected the removal (the reason is in the
Event Router plugin) and the AAS keeps working. Uploading the same `.aasx` again ends the pending
removal.

When an element disappears from the graph (archived, or its IFC model withdrawn), its AAS link is
hidden, not removed: it shows again when the element comes back.
