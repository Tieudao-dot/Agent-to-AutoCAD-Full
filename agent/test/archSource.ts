/**
 * Nâng cấp đợt I2 (docs/ban-giao/nang-cap-i2.md): the 3D architecture defaults moved to Core/ArchNumbers.cs and the old names
 * read them (`DefaultRiser = ArchNumbers.StairRiser`). Tests that compare the assistant's tables with a plugin source file read
 * that file through this: every `ArchNumbers.Name` is replaced by its number, so the same comparisons still check the same values.
 */
import fs from 'node:fs';
import path from 'node:path';

export function withArchNumbers(cs: string, repo: string): string {
  const arch = fs.readFileSync(path.join(repo, 'plugin', 'ClaudeCAD.Plugin', 'Core', 'ArchNumbers.cs'), 'utf8');
  const values = new Map<string, string>();
  for (const line of arch.split(/\r?\n/)) {
    if (!/public const (double|int) /.test(line)) continue;
    for (const m of line.matchAll(/(\w+) = (-?[0-9.]+)/g)) values.set(m[1]!, m[2]!);
  }
  return cs.replace(/ArchNumbers\.(\w+)/g, (all, name: string) => values.get(name) ?? all);
}
