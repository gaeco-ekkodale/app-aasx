// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

import { DragEvent, useRef, useState } from 'react'
import { useMutation } from '@tanstack/react-query'
import { uploadAasx } from '../api/aasx'
import type { UploadResult } from '../types'
import { isAasxFile, STATUS_TEXT } from '../utils/labels'
import { primaryButton } from '../shared/ui'
import { notify } from '../features/progress/progressBoard'
import { useUseCase } from '../shared/useCase'

/**
 * .aasx upload for one element (POST /api/elements/{id}/aasx): drag & drop or file dialog.
 * The service checks the file in, links it to the element and answers created / updated /
 * linked / unchanged / restored; a failed request is shown as "error".
 */
export function AasxUpload({
  elementId,
  onUploaded,
}: {
  elementId: string
  onUploaded: (result: UploadResult) => void
}) {
  const useCase = useUseCase()
  const input = useRef<HTMLInputElement>(null)
  const [dragOver, setDragOver] = useState(false)
  const [rejected, setRejected] = useState<string | null>(null)
  const [fileName, setFileName] = useState<string | null>(null)

  const mutation = useMutation({
    mutationFn: (file: File) => uploadAasx(useCase, elementId, file),
    onSuccess: (result) => {
      const status = STATUS_TEXT[result.status]
      notify({ severity: result.status === 'unchanged' ? 'info' : 'success', title: status.title })
      onUploaded(result)
    },
    onError: (error) => notify({ severity: 'error', title: error instanceof Error ? error.message : String(error) }),
  })

  const start = (file: File | undefined) => {
    if (!file) return
    setFileName(file.name)
    if (!isAasxFile(file)) {
      setRejected(`„${file.name}“ ist keine .aasx-Datei.`)
      mutation.reset()
      return
    }
    setRejected(null)
    mutation.mutate(file)
  }

  const onDrop = (e: DragEvent) => {
    e.preventDefault()
    setDragOver(false)
    start(e.dataTransfer.files?.[0])
  }

  const busy = mutation.isPending

  return (
    <div className="space-y-3">
      <div
        onDragOver={(e) => {
          e.preventDefault()
          if (!busy) setDragOver(true)
        }}
        onDragLeave={() => setDragOver(false)}
        onDrop={busy ? (e) => e.preventDefault() : onDrop}
        className={`flex flex-col items-center justify-center gap-2 rounded-lg border-2 border-dashed px-4 py-6 text-center text-sm transition-colors ${
          dragOver ? 'border-primary bg-primary/5' : 'border-gray-300 bg-gray-50'
        }`}
        data-testid="aasx-dropzone"
      >
        <span className="text-gray-600">
          {busy ? `„${fileName}“ wird hochgeladen…` : 'Datei hierher ziehen oder'}
        </span>
        <button
          type="button"
          disabled={busy}
          onClick={() => input.current?.click()}
          className={primaryButton}
        >
          Datei auswählen
        </button>
        <input
          ref={input}
          type="file"
          accept=".aasx"
          className="hidden"
          onChange={(e) => {
            start(e.target.files?.[0])
            e.target.value = '' // the same file again triggers a new upload
          }}
        />
      </div>

      {rejected && <StatusBox tone="error" title="Datei abgelehnt" text={rejected} />}
      {mutation.isError && (
        <StatusBox
          tone="error"
          title={STATUS_TEXT.error.title}
          text={mutation.error instanceof Error ? mutation.error.message : String(mutation.error)}
        />
      )}
      {mutation.isSuccess && (
        <StatusBox
          tone={STATUS_TEXT[mutation.data.status].tone}
          title={`${STATUS_TEXT[mutation.data.status].title}${fileName ? ` – ${fileName}` : ''}`}
          text={STATUS_TEXT[mutation.data.status].text}
        />
      )}
    </div>
  )
}

function StatusBox({ tone, title, text }: { tone: 'ok' | 'info' | 'error'; title: string; text: string }) {
  const color = {
    ok: 'border-emerald-200 bg-emerald-50 text-emerald-900',
    info: 'border-gray-200 bg-white text-gray-900',
    error: 'border-red-200 bg-red-50 text-red-900',
  }[tone]
  return (
    <div className={`rounded-md border p-3 text-sm ${color}`} role={tone === 'error' ? 'alert' : 'status'}>
      <div className="font-semibold">{title}</div>
      {text && <div className="mt-0.5">{text}</div>}
    </div>
  )
}
