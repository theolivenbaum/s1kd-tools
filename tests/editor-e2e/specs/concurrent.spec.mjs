import { test, expect } from '@playwright/test';
import { openEditor, PROCEDURE } from './_editor.mjs';

/**
 * Two authors in one data module.
 *
 * A block's path is only valid against the revision it was projected from, and
 * somebody else's insert renumbers the paths after it. So every edit names the
 * revision its author was looking at, and the server applies it there and merges
 * the result into the current text. These tests are that claim: an edit made on a
 * page that is out of date still lands on the element its author pointed at.
 */
test.describe('two authors in one data module', () => {
    const MAIN = '/dmodule[1]/content[1]/procedure[1]/mainProcedure[1]';

    test('an edit made on a stale page lands on its element after a concurrent insert', async ({ page }) => {
        const editor = await openEditor(page, PROCEDURE);
        const path = `${MAIN}/proceduralStep[1]/proceduralStep[1]/para[1]`;

        await expect(editor.text(path)).toContainText('Make sure that the mounting flange');

        // Somebody else puts a step in front of the first one. This page is not told:
        // it still shows the revision it opened, and its paths are now off by one.
        const before = await editor.state();
        const inserted = await page.request.post(`/api/documents/${PROCEDURE}/commands`, {
            data: {
                commands: [{ op: 'insert', path: `${MAIN}/proceduralStep[1]`, position: 'before', element: 'proceduralStep' }],
                revision: before.revision,
            },
        });
        expect(inserted.ok()).toBe(true);

        await editor.retype(path, 'Make sure the flange is clean.');

        const after = await editor.state();
        expect(after.xml).toContain('Make sure the flange is clean.');
        expect(after.xml).not.toContain('Make sure that the mounting flange');

        // The edit went to the step that was first, which is now second; the new
        // first step is still the empty one the other author made.
        const steps = [...after.model.sections.flatMap(s => s.blocks)];
        expect(JSON.stringify(steps)).toContain(`${MAIN}/proceduralStep[2]/proceduralStep[1]/para[1]`);
        expect(after.xml.match(/<proceduralStep/g).length).toBe(before.xml.match(/<proceduralStep/g).length + 1);
    });

    test('two edits to the same sentence are refused rather than guessed', async ({ page }) => {
        const editor = await openEditor(page, PROCEDURE);
        const path = `${MAIN}/proceduralStep[1]/proceduralStep[1]/para[1]`;

        const before = await editor.state();
        const theirs = await page.request.post(`/api/documents/${PROCEDURE}/commands`, {
            data: {
                commands: [{ op: 'setText', path, runs: [{ text: 'Their version of the sentence.' }] }],
                revision: before.revision,
            },
        });
        expect(theirs.ok()).toBe(true);

        const mine = await page.request.post(`/api/documents/${PROCEDURE}/commands`, {
            data: {
                commands: [{ op: 'setText', path, runs: [{ text: 'My version of the sentence.' }] }],
                revision: before.revision,
            },
        });
        expect(mine.status()).toBe(409);

        expect(await editor.xml()).toContain('Their version of the sentence.');
    });

    test('a state that arrives while the author types waits until they leave the block', async ({ page }) => {
        const editor = await openEditor(page, PROCEDURE);
        const typing = `${MAIN}/proceduralStep[1]/proceduralStep[2]/para[1]`;
        const other = `${MAIN}/proceduralStep[1]/proceduralStep[1]/para[1]`;

        await editor.text(typing).click();
        await page.keyboard.press('ControlOrMeta+End');
        await page.keyboard.type(' TYPED HERE');

        // Somebody else edits another block, and the host hands the new state to the
        // client while the sentence above is still uncommitted.
        const before = await editor.state();
        await page.request.post(`/api/documents/${PROCEDURE}/commands`, {
            data: { commands: [{ op: 'setText', path: other, runs: [{ text: 'Changed elsewhere.' }] }], revision: before.revision },
        });
        await page.evaluate(() => window.s1kdClient.ReceiveLatestAsync());

        // Nothing was thrown away, and the other change is not drawn yet.
        await expect(editor.text(typing)).toContainText('TYPED HERE');
        await expect(editor.text(other)).not.toContainText('Changed elsewhere.');

        await editor.commit();

        const xml = await editor.xml();
        expect(xml).toContain('TYPED HERE');
        expect(xml).toContain('Changed elsewhere.');
        await expect(editor.text(other)).toContainText('Changed elsewhere.');
        await expect(editor.text(typing)).toContainText('TYPED HERE');
    });
});
