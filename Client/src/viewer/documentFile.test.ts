// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

import { afterEach, describe, expect, it, vi } from 'vitest'
import type { FileRef } from '../plugin/props'
import { viewerBarDocuments } from './documentFile'

const pdf = (title: string) => ({ title, format: 'pdf', blob: new Blob(['%PDF-1.7 …'], { type: 'text/html' }) })

describe('viewerBarDocuments', () => {
  afterEach(() => vi.restoreAllMocks())

  it('hands a PDF to showFile as a blob URL typed as PDF', async () => {
    const showFile = vi.fn<(file: FileRef | null) => void>()

    await viewerBarDocuments(showFile).open(pdf('Manual.pdf'))

    const file = showFile.mock.calls[0][0]!
    expect(file).toMatchObject({ title: 'Manual.pdf', format: 'pdf', mimeType: 'application/pdf' })
    expect(file.url).toMatch(/^blob:/)
  })

  it('revokes the URL shown before only after showFile has the next file', async () => {
    const order: string[] = []
    const showFile = vi.fn((file: FileRef | null) => order.push(`show ${file?.title}`))
    vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => order.push('revoke'))
    const documents = viewerBarDocuments(showFile)

    await documents.open(pdf('First.pdf'))
    await documents.open(pdf('Second.pdf'))

    expect(order).toEqual(['show First.pdf', 'show Second.pdf', 'revoke'])
  })

  it('removes its file from the bar before revoking it when disposed', async () => {
    const order: string[] = []
    const showFile = vi.fn((file: FileRef | null) => order.push(file ? 'show' : 'remove'))
    vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => order.push('revoke'))
    const documents = viewerBarDocuments(showFile)

    await documents.open(pdf('Manual.pdf'))
    documents.dispose()
    documents.dispose()

    expect(order).toEqual(['show', 'remove', 'revoke'])
  })

  it('leaves the bar alone when a PDF is no PDF', async () => {
    const showFile = vi.fn()
    const fake = { title: 'Fake.pdf', format: 'pdf', blob: new Blob(['<html>']) }

    await expect(viewerBarDocuments(showFile).open(fake)).rejects.toThrow('kein PDF')
    expect(showFile).not.toHaveBeenCalled()
  })
})
