# Using AASX

AASX attaches a manufacturer's Asset Administration Shell (AAS) to a building element and shows it
afterwards. An AAS (German *Verwaltungsschale*) is the digital twin of a product as the manufacturer
delivers it, packed into an `.aasx` file. AASX reads two of its parts:

- **Digital Nameplate** (IDTA 02006, *Typenschild*): manufacturer, product designation, type, serial
  number, year of construction, …
- **Handover Documentation** (IDTA 02004, *Übergabedokumentation*): operating manuals, data sheets,
  maintenance instructions, usually as PDF.

The AAS itself is stored in BaSyx; gaeco keeps only the link between the AAS and the element. What you
see is always read from BaSyx. The user interface is in German; labels are quoted as they appear.

How to sign in, pick use cases and grant rights in general: the
[gaeco user guide](https://github.com/gaeco-ekkodale/gaeco/tree/main/docs/user).

## Pages

1. [Before you start](01-before-you-start.md): use case, roles, the `.aasx` file, the page layout
2. [Choose an element](02-choose-an-element.md): building, structure and search
3. [Upload an AAS](03-upload-an-aas.md): the upload and its messages
4. [Read nameplate and documents](04-read-nameplate-and-documents.md): the AAS cards and documents
5. [Remove a wrongly attached AAS](05-remove-an-aas.md): removing a link
6. [The viewer AAS next to other apps](06-viewer-next-to-other-apps.md): the viewer in the viewer bar
7. [Ask an AI about AAS](07-ask-an-ai.md): gaeco-mcp and the aas-mcp-servers
8. [Setting it up](08-setting-it-up.md): use cases, rights and roles an administrator grants
