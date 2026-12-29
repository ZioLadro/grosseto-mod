// Writes src/GrossetoMod.Core/Map/Signs.cs from tools/Ads/signs.js, so that the sheet and the town know the same shops.
import { readFileSync, writeFileSync } from 'node:fs';
import vm from 'node:vm';
const box = { module: {} };
vm.runInNewContext(readFileSync(new URL('./Ads/signs.js', import.meta.url), 'utf8'), box);
const signs = box.module.exports;
const looks = /^(board|flat|box|neon|gold|relief|bands|wood|oval)$/;
for (const s of signs) if (!looks.test(s.look) || !/^#[0-9a-f]{6}$/.test(s.back) || !/^#[0-9a-f]{6}$/.test(s.ink)) throw new Error('bad row: ' + JSON.stringify(s));
if (new Set(signs.map(s => s.name)).size !== signs.length) throw new Error('a shop is there twice');
const hex = c => '0x' + c.slice(1).toUpperCase();
writeFileSync(new URL('../src/GrossetoMod.Core/Map/Signs.cs', import.meta.url), `namespace GrossetoMod.Core.Map;

/// <summary>The real shops of Grosseto. Written by tools/signs.mjs from tools/Ads/signs.js: change that one.</summary>
public static class Signs
{
    /// <param name="Street">Inside the walls; empty for a shop of another part of the town, which goes where there is room.</param>
    /// <param name="Back">Colour of the board, for its sides and for whoever sees it from afar.</param>
    /// <param name="Lit">With a lamp inside.</param>
    public sealed record Sign(string Name, string Street, uint Back, bool Lit);

    public static readonly IReadOnlyList<Sign> All = new Sign[]
    {
${signs.map(s => `        new(${JSON.stringify(s.name)}, ${JSON.stringify(s.street)}, ${hex(s.back)}, ${s.look === 'box' || s.look === 'neon'}),`).join('\n')}
    };
}
`);
console.log(signs.length, 'signs;', signs.filter(s => s.street).length, 'in the old town;', new Set(signs.map(s => s.font)).size, 'fonts');
