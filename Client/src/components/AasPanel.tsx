// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

import { useState } from 'react'
import { fetchDocument, removeAas } from '../api/aasx'
import type { AasDocument, ElementAas, RemoveResult } from '../types'
import { Disclosure, ErrorBox, Fields, Menu, smallButton, type MenuItem } from '../shared/ui'
import { aasHeading, keyFacts } from '../utils/labels'
import { useDocumentViewer } from '../viewer/documentViewerContext'
import { useUseCase } from '../shared/useCase'
import { notify } from '../features/progress/progressBoard'

/**
 * One AAS linked to an element (GET /api/elements/{id}/aas) as a card: product and manufacturer,
 * the key facts of the digital nameplate and the handover documents first; the full nameplate and
 * the identifiers on request. The content is read live from BaSyx by the service; documents come
 * through its file proxy (GET /api/aas/{aasNodeId}/files/...).
 */
export function AasPanel({
  aas,
  elementId,
  onRemoved,
  defaultOpen = true,
}: {
  aas: ElementAas
  /** With onRemoved: the element the AAS can be removed from. Without, the panel is read-only. */
  elementId?: string
  onRemoved?: (result: RemoveResult) => void
  /** Several AAS at one element: only the first starts open, the others show their summary line. */
  defaultOpen?: boolean
}) {
  const useCase = useUseCase()
  const [open, setOpen] = useState(defaultOpen)
  const [confirming, setConfirming] = useState(false)
  const [removing, setRemoving] = useState(false)
  const [removeError, setRemoveError] = useState<unknown>(null)

  const { title, subtitle } = aasHeading(aas)
  const facts = keyFacts(aas)
  const canRemove = !!onRemoved && !!elementId && !!aas.nodeId

  const remove = async () => {
    setRemoveError(null)
    setRemoving(true)
    try {
      onRemoved?.(await removeAas(useCase, elementId!, aas.nodeId))
      notify({ severity: 'success', title: `${title} entfernt` })
    } catch (e) {
      setRemoveError(e)
    } finally {
      setRemoving(false)
      setConfirming(false)
    }
  }

  const menu: MenuItem[] = [
    ...(canRemove ? [{ label: 'Vom Bauteil entfernen…', onSelect: () => setConfirming(true), danger: true }] : []),
  ]

  // Without content from BaSyx an empty nameplate says nothing about the product.
  const summary = aas.available
    ? [
        aas.nameplate.length ? 'Typenschild' : 'kein Typenschild',
        `${aas.documents.length} Dokument${aas.documents.length === 1 ? '' : 'e'}`,
      ].join(' · ')
    : 'Inhalt nicht geladen'

  return (
    <section className="rounded-lg border border-gray-200 bg-white shadow-sm">
      <header className="flex items-start gap-2 px-4 py-3">
        <button
          type="button"
          onClick={() => setOpen((o) => !o)}
          aria-expanded={open}
          className="flex min-w-0 flex-1 items-start gap-2 text-left"
        >
          <span className={`mt-0.5 inline-block w-3 text-gray-400 transition-transform ${open ? 'rotate-90' : ''}`}>▸</span>
          <span className="min-w-0">
            <span className="block font-semibold text-gray-900">{title}</span>
            <span className="block text-sm text-gray-500">{[subtitle, open ? undefined : summary].filter(Boolean).join(' · ')}</span>
          </span>
        </button>
        {aas.basyxViewerUrl && (
          <a
            href={aas.basyxViewerUrl}
            target="_blank"
            rel="noopener noreferrer"
            className={`${smallButton} shrink-0`}
            title="Verwaltungsschale in der BaSyx Web UI öffnen"
          >
            In BaSyx öffnen ↗
          </a>
        )}
        {menu.length > 0 && <Menu label={`Aktionen für ${title}`} items={menu} />}
      </header>

      {confirming && (
        <div
          className="mx-4 mb-3 flex flex-wrap items-center gap-2 rounded-md border border-red-200 bg-red-50 px-3 py-2 text-sm text-red-900"
          role="alertdialog"
          aria-label={`${title} entfernen`}
          aria-describedby={`remove-${aas.nodeId}`}
          onKeyDown={(e) => {
            if (e.key === 'Escape' && !removing) setConfirming(false)
          }}
        >
          <span id={`remove-${aas.nodeId}`} className="min-w-0 flex-1">
            Verwaltungsschale von diesem Bauteil entfernen? Hängt sie an keinem anderen Bauteil, wird sie auch aus dem Graphen
            und, sobald die Plattform das Entfernen übernommen hat, aus BaSyx gelöscht.
          </span>
          <button
            type="button"
            autoFocus
            onClick={() => setConfirming(false)}
            disabled={removing}
            className={smallButton}
          >
            Abbrechen
          </button>
          <button
            type="button"
            onClick={remove}
            disabled={removing}
            className="rounded-md bg-red-600 px-2.5 py-1 font-medium text-white hover:bg-red-700 disabled:bg-red-300"
          >
            {removing ? 'Wird entfernt…' : 'Entfernen'}
          </button>
        </div>
      )}
      {!!removeError && <ErrorBox error={removeError} prefix="Entfernen fehlgeschlagen" />}

      {aas.removalPending && (
        <p className="mx-4 mb-3 rounded-md border border-amber-200 bg-amber-50 p-2 text-sm text-amber-900" role="status">
          Entfernen ausstehend: Die Plattform hat das Entfernen noch nicht übernommen. Bleibt der Hinweis, wurde es abgelehnt
          (Grund in der Router-Ansicht); die Verwaltungsschale funktioniert weiter. Erneutes Hochladen derselben .aasx hebt
          das Entfernen auf.
        </p>
      )}

      {!aas.available && (
        <p className="mx-4 mb-3 rounded-md border border-amber-200 bg-amber-50 p-2 text-sm text-amber-900">
          Der Inhalt der Verwaltungsschale ist gerade nicht erreichbar{aas.error ? ` (${aas.error})` : ''}.
        </p>
      )}

      {open && (
        <div className="space-y-4 border-t border-gray-100 px-4 py-4">
          {facts.length > 0 && (
            <dl className="grid grid-cols-[repeat(auto-fill,minmax(9rem,1fr))] gap-2">
              {facts.map((f) => (
                <div key={f.key} className="rounded-md bg-gray-50 px-3 py-2">
                  <dt className="text-xs text-gray-500">{f.label}</dt>
                  <dd className="text-sm font-medium text-gray-900 [overflow-wrap:anywhere]">{f.value}</dd>
                </div>
              ))}
            </dl>
          )}

          <div>
            <h3 className="mb-1 text-xs font-semibold uppercase tracking-wide text-gray-500">Dokumente</h3>
            {aas.documents.length ? (
              <ul className="divide-y divide-gray-100">
                {aas.documents.map((doc, i) => (
                  <DocumentRow key={`${doc.path ?? doc.url}-${i}`} aasNodeId={aas.nodeId} doc={doc} />
                ))}
              </ul>
            ) : (
              <p className="text-sm text-gray-500">
                {aas.available ? 'Der Hersteller hat keine Dokumente mitgeliefert.' : 'Die Dokumente konnten nicht geladen werden.'}
              </p>
            )}
          </div>

          <div className="space-y-2 border-t border-gray-100 pt-3">
            {aas.nameplate.length > 0 && (
              <Disclosure summary="Alle Typenschild-Daten">
                <Fields rows={aas.nameplate.map((f) => [f.label, f.value] as [string, string])} />
              </Disclosure>
            )}
            <Disclosure summary="Technische Details">
              <Fields
                rows={[
                  ['AAS-ID', aas.aasId || '—'],
                  ['Asset-ID', aas.globalAssetId ?? '—'],
                  ['Kurzname (idShort)', aas.idShort ?? '—'],
                  ...(aas.aasEndpoint ? ([['Endpunkt', aas.aasEndpoint]] as [string, string][]) : []),
                ]}
              />
            </Disclosure>
          </div>
        </div>
      )}
    </section>
  )
}

const extension = (doc: AasDocument) => (doc.fileName ?? doc.path ?? '').split('/').pop()?.split('.').slice(1).pop()?.toLowerCase()

const isPdf = (doc: AasDocument, blob?: Blob) =>
  /pdf/i.test(doc.contentType ?? blob?.type ?? '') || extension(doc) === 'pdf'

/** The format the viewer is picked by: pdf for a PDF, else the file extension. */
const formatOf = (doc: AasDocument, blob?: Blob) => (isPdf(doc, blob) ? 'pdf' : extension(doc))

function fileType(doc: AasDocument) {
  return isPdf(doc) ? 'PDF' : (extension(doc) ?? 'Datei').toUpperCase()
}

function DocumentRow({ aasNodeId, doc }: { aasNodeId: string; doc: AasDocument }) {
  const useCase = useUseCase()
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const viewer = useDocumentViewer()

  // The file proxy needs the bearer token, so a plain link cannot open it: the file is fetched
  // and handed over as a blob. It opens in the host's viewer bar or the pane next to the element
  // when there is a viewer for its format (a PDF always); other files download.
  const open = async () => {
    setError(null)
    // A file outside the package (the AAS names an http(s) URL): open it where it lives.
    if (doc.url && /^https?:\/\//i.test(doc.url)) {
      window.open(doc.url, '_blank', 'noopener,noreferrer')
      return
    }
    setBusy(true)
    try {
      const blob = await fetchDocument(useCase, aasNodeId, doc)
      const format = formatOf(doc, blob)
      if (viewer.canShow(format)) {
        await viewer.open({ title: doc.title, blob, format })
        return
      }
      // Never rendered here: the content type of the manufacturer's file is not trusted.
      const url = URL.createObjectURL(new Blob([blob], { type: 'application/octet-stream' }))
      const a = document.createElement('a')
      a.href = url
      a.download = doc.fileName ?? doc.path?.split('/').pop() ?? 'dokument'
      a.click()
      setTimeout(() => URL.revokeObjectURL(url), 60_000)
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e))
    } finally {
      setBusy(false)
    }
  }

  return (
    <li>
      <button type="button" onClick={open} disabled={busy} className="flex w-full items-start gap-3 rounded-md px-1 py-2 text-left text-sm hover:bg-gray-50 disabled:opacity-60">
        <span className={`mt-0.5 rounded px-1.5 py-0.5 text-[10px] font-semibold ${isPdf(doc) ? 'bg-red-50 text-red-700' : 'bg-gray-100 text-gray-600'}`}>
          {fileType(doc)}
        </span>
        <span className="min-w-0 flex-1">
          <span className="block text-primary">{doc.title}</span>
          <span className="block text-xs text-gray-500 [overflow-wrap:anywhere]">
            {[doc.documentClass, doc.language, doc.fileName].filter(Boolean).join(' · ')}
          </span>
          {error && <span className="block text-xs text-red-700">Öffnen fehlgeschlagen: {error}</span>}
        </span>
        {busy && <span className="text-xs text-gray-500">lädt…</span>}
      </button>
    </li>
  )
}
