/**
 * Nâng cấp đợt I1 (docs/ban-giao/nang-cap-i1.md): company_numbers on the assistant side: deferred, every plan, the schema
 * (a proposal always has its quote), the card for an existing export file, scanned pages as pictures, one prompt line.
 */
import assert from 'node:assert/strict';
import { describe, it } from 'node:test';
import { z } from 'zod';
import { F5_CARD_TOOLS } from '../src/agent/confirmation.js';
import { contextPreamble } from '../src/agent/content.js';
import { parsePluginMessage } from '../src/ipc/protocol.js';
import { systemPromptFor } from '../src/agent/systemPrompt.js';
import { toNumbersResult } from '../src/tools/companyNumbers.js';
import { ALWAYS_LOADED_TOOLS, buildTools } from '../src/tools/index.js';

const bridge = { call: async () => ({ id: 'x', ok: true as const, result: {} }), status: () => {} };
const tools = buildTools(bridge);
const schemaOf = (n: string) => z.object((tools.find((t) => t.name === n) as any).inputSchema as z.ZodRawShape);

describe('I1: company standard numbers from documents', () => {
  it('one deferred tool on every plan, with the card for an existing export file', () => {
    assert.ok(tools.some((t) => t.name === 'company_numbers'));
    assert.ok(!ALWAYS_LOADED_TOOLS.includes('company_numbers'));
    assert.ok(F5_CARD_TOOLS.has('company_numbers'));
    for (const p of ['2d', '3d', '2d3d'] as const) assert.match(systemPromptFor(p), /company_numbers/);
    const d = (tools.find((t) => t.name === 'company_numbers') as any).description as string;
    assert.match(d, /NOTHING is used before the user presses Lưu/);
    assert.match(d, /Never propose a number without its quote/);
  });

  it('a proposal needs its code, value and quote; the actions are known', () => {
    const s = schemaOf('company_numbers');
    const ok = { code: 's.cover_beam', value: 3, unit: 'cm', quote: 'Lớp bảo vệ dầm 3 cm', page: 'tr. 4', file: 'C:\\a\\quy dinh.pdf' };
    assert.ok(s.safeParse({ action: 'propose', name: 'ABC', numbers: [ok] }).success);
    assert.ok(s.safeParse({ action: 'propose', name: 'ABC', numbers: [{ code: 's.cover_column', value: 35, quote: 'cột 35', from_user: true }] }).success);
    assert.ok(!s.safeParse({ action: 'propose', name: 'ABC', numbers: [{ ...ok, quote: '' }] }).success, 'no quote');
    assert.ok(!s.safeParse({ action: 'propose', name: 'ABC', numbers: [{ ...ok, value: -1 }] }).success);
    assert.ok(!s.safeParse({ action: 'save', name: 'ABC' }).success, 'Claude cannot save: only the card does');
    for (const a of ['catalog', 'read_document', 'show', 'use', 'export', 'import', 'review_pending', 'delete']) assert.ok(s.safeParse({ action: a }).success, a);
    assert.ok(s.safeParse({ action: 'use', default: true }).success);
  });

  it('scanned pages come back as pictures Claude can read, the rest as text', () => {
    const r = toNumbersResult({ id: 'x', ok: true, result: { file: 'a.pdf', pages: [], page_images: [{ page: 'tr. 2', png_base64: 'iVBORw0KGgo=' }] } } as any) as any;
    assert.equal(r.content.filter((c: any) => c.type === 'image').length, 1);
    assert.match(r.content[0].text, /from_image: true/);
    assert.ok(!JSON.stringify(r.content.at(-1)).includes('png_base64'));
    const t = toNumbersResult({ id: 'x', ok: true, result: { pages: [{ page: 'tr. 1', text: 'neo 30d' }] } } as any) as any;
    assert.equal(t.content.length, 1);
    assert.equal(t.content[0].type, 'text');
  });

  it('Test & sửa I1: every message names the company standard in use (absent = plugin defaults)', () => {
    const m = parsePluginMessage({ type: 'user_message', text: 'vẽ thép dầm', context: { company_numbers: '  Công ty ABC  ' } }) as any;
    assert.equal(m.context.company_numbers, 'Công ty ABC');
    const text = contextPreamble(m).join('\n');
    assert.match(text, /Bộ chuẩn công ty đang dùng cho số mặc định: "Công ty ABC"/);
    const none = parsePluginMessage({ type: 'user_message', text: 'x', context: { company_numbers: 5 } }) as any;
    assert.equal(none.context?.company_numbers, undefined);
    assert.doesNotMatch(contextPreamble({ type: 'user_message', text: 'x' } as never).join('\n'), /Bộ chuẩn công ty đang dùng/);
    assert.match(systemPromptFor('2d3d'), /picks layers \/ styles only; the numbers always follow the standard in use/);
  });
});

describe('I1: the standard in use reaches Claude', () => {
  it('each message names the standard in use; the tool descriptions say their defaults may follow it', async () => {
    const { parsePluginMessage } = await import('../src/ipc/protocol.js');
    const { contextPreamble } = await import('../src/agent/content.js');
    const m = parsePluginMessage({ type: 'user_message', text: 'x', context: { company_numbers: '  ABC  ' } }) as any;
    assert.equal(m.context.company_numbers, 'ABC');
    assert.ok(contextPreamble(m).some((l: string) => l.includes('"ABC"') && l.includes('company_numbers')));
    const none = parsePluginMessage({ type: 'user_message', text: 'x', context: { company_numbers: '  ' } }) as any;
    assert.ok(!contextPreamble(none).some((l: string) => l.includes('Bộ chuẩn công ty')));
    for (const n of ['terrain', 'draw_mep', 'build_footing', 'draw_rebar']) {
      const d = (tools.find((t) => t.name === n) as any).description as string;
      assert.match(d, /company standard is in use \(company_numbers\)/, n);
    }
  });
});
