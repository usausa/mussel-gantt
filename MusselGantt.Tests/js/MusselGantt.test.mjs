import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import {
    band, hiddenRows, shiftRange, clampShift, revealShift, visibleRange, covers, windowFor,
    weekday, createCalendar, moveDates, moveTo, startDates, finishDates, progressAt, donePosition, formatDate, fill,
    keyName, commandKey, pathPoints, polylineDistance, linkType, typeEnds, connectReason, nextMenuIndex, edgeScroll,
    dateParts, dayNumber, monthGrid, formatYearMonth, formatEditDate, parseClipboard, toTsv, splitList, nextIndex, filterItems, currentItem,
    canDrawAt
} from '../../MusselGantt/wwwroot/MusselGantt.js';

const scale = JSON.parse(readFileSync(new URL('./fixtures/scale.json', import.meta.url), 'utf8'));
const limits = scale.limits;
const schedule = JSON.parse(readFileSync(new URL('./fixtures/schedule.json', import.meta.url), 'utf8'));
const first = 739914;
const day = (y, m, d) => 739921 + Math.round((Date.UTC(y, m - 1, d) - Date.UTC(2026, 10, 2)) / 86400000);

test('bands follow the same day widths as the C# code', () => {
    for (const item of scale.bands) {
        assert.equal(band(item.width, limits), item.band, `width ${item.width}`);
    }
});

test('zooming out past a limit hides the rows whose unit changes', () => {
    assert.deepEqual(hiddenRows(24, 18, limits), { lower: true, upper: false });
    assert.deepEqual(hiddenRows(24, 21, limits), { lower: false, upper: false });
    assert.deepEqual(hiddenRows(8, 4, limits), { lower: true, upper: true });
    assert.deepEqual(hiddenRows(4, 1, limits), { lower: true, upper: false });
});

test('zooming in never hides a row', () => {
    assert.deepEqual(hiddenRows(4, 30, limits), { lower: false, upper: false });
});

test('the table columns shift only by the part that does not fit', () => {
    assert.equal(shiftRange(856, 510), 346);
    assert.equal(shiftRange(400, 510), 0);
    assert.equal(clampShift(-20, 346), 0);
    assert.equal(clampShift(500, 346), 346);
});

test('a hidden cell comes into view with the least shift', () => {
    assert.equal(revealShift(0, 600, 100, 510), 190);
    assert.equal(revealShift(300, 100, 100, 510), 100);
    assert.equal(revealShift(100, 200, 100, 510), 100);
    assert.equal(revealShift(0, 0, 800, 510), 0);
});

test('the visible range is counted in rows and days', () => {
    const range = visibleRange({ top: 280, height: 560, left: 240, width: 464, rowHeight: 28, dayWidth: 24, rows: 100, days: 50 });

    assert.deepEqual(range, { first: 10, last: 29, dayFirst: 10, dayLast: 29 });
});

test('the visible range stops at the last row and day', () => {
    const range = visibleRange({ top: 0, height: 1000, left: 0, width: 2000, rowHeight: 28, dayWidth: 24, rows: 5, days: 10 });

    assert.deepEqual(range, { first: 0, last: 4, dayFirst: 0, dayLast: 9 });
});

test('the drawn window adds half a screen of rows and a screen of days', () => {
    const window = windowFor({ first: 10, last: 29, dayFirst: 10, dayLast: 29 });

    assert.deepEqual(window, { first: 0, last: 39, dayFirst: 0, dayLast: 49 });
    assert.ok(covers(window, { first: 10, last: 29, dayFirst: 10, dayLast: 29 }));
    assert.ok(!covers(window, { first: 10, last: 40, dayFirst: 10, dayLast: 29 }));
});

test('working days match the C# calendar', () => {
    for (const item of schedule.calendars) {
        const calendar = createCalendar(item);
        item.working.forEach((working, index) => {
            assert.equal(calendar.isWorking(first + index), working, `${item.name} day ${index}`);
        });
        for (const [start, count, result] of item.adds) {
            assert.equal(calendar.add(start, count), result, `${item.name} add ${start} ${count}`);
        }
    }
});

test('moving keeps the working days like the C# code', () => {
    for (const item of schedule.calendars) {
        const calendar = createCalendar(item);
        for (const [start, finish, to, expected] of item.moves) {
            assert.equal(moveTo(calendar, { start, finish }, to).finish, expected, `${item.name} ${start}-${finish} to ${to}`);
        }
    }
});

test('the done edge matches the C# bars', () => {
    for (const item of schedule.calendars) {
        const calendar = createCalendar(item);
        for (const [start, finish, progress, expected] of item.done) {
            assert.ok(Math.abs(donePosition(calendar, { start, finish }, progress) - expected) < 1e-6, `${item.name} ${start}-${finish} ${progress}%`);
        }
    }
});

test('dates are written like the table cells', () => {
    for (const item of schedule.dates) {
        for (const [value, expected] of item.samples) {
            assert.equal(formatDate(value, item.texts), expected, `${item.culture} ${value}`);
        }

        for (const [value, expected] of item.edits) {
            assert.equal(formatEditDate(value, item.texts), expected, `${item.culture} ${value}`);
        }
    }
});

test('day numbers start on a Monday', () => {
    assert.equal(weekday(0), 1);
    assert.equal(weekday(day(2026, 11, 29)), 0);
    assert.equal(first, day(2026, 10, 26));
});

test('a moved bar lands on the nearest working day in the direction of the move', () => {
    const calendar = createCalendar({ off: [0, 6], days: [] });
    const task = { start: day(2026, 11, 2), finish: day(2026, 11, 4) };
    assert.deepEqual(moveDates(calendar, task, 5, false), { start: day(2026, 11, 9), finish: day(2026, 11, 11) });
    assert.deepEqual(moveDates(calendar, task, -2, false), { start: day(2026, 10, 30), finish: day(2026, 11, 3) });
    assert.deepEqual(moveDates(calendar, task, 4, false), { start: day(2026, 11, 6), finish: day(2026, 11, 10) });
    assert.deepEqual(moveDates(calendar, task, 5, true), { start: day(2026, 11, 7), finish: day(2026, 11, 9) });
    assert.deepEqual(moveDates(calendar, { ...task, milestone: true, finish: task.start }, 5, false), { start: day(2026, 11, 9), finish: day(2026, 11, 9) });
    assert.deepEqual(moveDates(calendar, task, 0, false), { start: task.start, finish: task.finish });
});

test('the ends snap to working days and never cross', () => {
    const calendar = createCalendar({ off: [0, 6], days: [] });
    const task = { start: day(2026, 11, 2), finish: day(2026, 11, 6) };
    assert.equal(startDates(calendar, task, day(2026, 10, 31), false).start, day(2026, 11, 2));
    assert.equal(startDates(calendar, task, day(2026, 11, 9), false).start, day(2026, 11, 6));
    assert.equal(startDates(calendar, task, day(2026, 10, 31), true).start, day(2026, 10, 31));
    assert.equal(finishDates(calendar, task, day(2026, 11, 8), false).finish, day(2026, 11, 6));
    assert.equal(finishDates(calendar, task, day(2026, 11, 1), false).finish, day(2026, 11, 2));
    assert.equal(finishDates(calendar, task, day(2026, 11, 8), true).finish, day(2026, 11, 8));
});

test('progress counts working days under the pointer', () => {
    const calendar = createCalendar({ off: [0, 6], days: [] });
    const task = { start: day(2026, 11, 5), finish: day(2026, 11, 10) };
    assert.equal(progressAt(calendar, task, task.start), 0);
    assert.equal(progressAt(calendar, task, day(2026, 11, 6)), 25);
    assert.equal(progressAt(calendar, task, day(2026, 11, 7) + 0.5), 50);
    assert.equal(progressAt(calendar, task, day(2026, 11, 8) + 0.9), 50);
    assert.equal(progressAt(calendar, task, day(2026, 11, 9) + 0.5), 63);
    assert.equal(progressAt(calendar, task, day(2026, 11, 20)), 100);
    assert.equal(progressAt(calendar, task, day(2026, 11, 1)), 0);
    for (const progress of [0, 25, 50, 75, 100]) {
        assert.equal(progressAt(calendar, task, donePosition(calendar, task, progress)), progress);
    }
});

test('formats fill numbered places', () => {
    assert.equal(fill('{0}({1})', '11/2', 'Mo'), '11/2(Mo)');
    assert.equal(fill('{1} {0}', 'a', 'b'), 'b a');
    assert.equal(fill('{{0}} {0}', 'x'), '{0} x');
});

test('keys are named from the physical key', () => {
    assert.equal(keyName({ key: 'z', code: 'KeyZ', ctrlKey: true }, false), 'Ctrl+Z');
    assert.equal(keyName({ key: 'Z', code: 'KeyZ', ctrlKey: true, shiftKey: true }, false), 'Ctrl+Shift+Z');
    assert.equal(keyName({ key: 'y', code: 'KeyZ', ctrlKey: true }, false), 'Ctrl+Z');
    assert.equal(keyName({ key: 'ArrowRight', code: 'ArrowRight', altKey: true }, false), 'Alt+ArrowRight');
    assert.equal(keyName({ key: '+', code: 'Equal', altKey: true, shiftKey: true }, false), 'Alt+Shift+Plus');
    assert.equal(keyName({ key: '=', code: 'Equal', ctrlKey: true }, false), 'Ctrl+Plus');
    assert.equal(keyName({ key: '-', code: 'NumpadSubtract', altKey: true, shiftKey: true }, false), 'Alt+Shift+Minus');
    assert.equal(keyName({ key: '*', code: 'NumpadMultiply', altKey: true, shiftKey: true }, false), 'Alt+Shift+Multiply');
    assert.equal(keyName({ key: 'F2', code: 'F2', shiftKey: true }, false), 'Shift+F2');
    assert.equal(keyName({ key: ' ', code: 'Space', shiftKey: true }, false), 'Shift+Space');
    assert.equal(keyName({ key: 'z', code: 'KeyZ', metaKey: true }, true), 'Ctrl+Z');
    assert.equal(keyName({ key: 'z', code: 'KeyZ', ctrlKey: true }, true), null);
    assert.equal(keyName({ key: 'Shift', code: 'ShiftLeft', shiftKey: true }, false), null);
});

test('command keys ignore the shift of plus and minus', () => {
    assert.equal(commandKey('Alt+Shift+Plus'), 'alt+plus');
    assert.equal(commandKey('Alt+Plus'), 'alt+plus');
    assert.equal(commandKey('Ctrl+Shift+Z'), 'ctrl+shift+z');
    assert.equal(commandKey('Alt+Shift+Multiply'), 'alt+multiply');
});

test('lines are hit near their segments', () => {
    const points = pathPoints('M10 14H22V70H40');
    assert.deepEqual(points, [{ x: 10, y: 14 }, { x: 22, y: 14 }, { x: 22, y: 70 }, { x: 40, y: 70 }]);
    assert.equal(polylineDistance(points, 16, 18), 4);
    assert.equal(polylineDistance(points, 30, 70), 0);
    assert.ok(polylineDistance(points, 60, 40) > 5);
    assert.deepEqual(pathPoints('M1.5 2.25H-3.5'), [{ x: 1.5, y: 2.25 }, { x: -3.5, y: 2.25 }]);
});

test('the dependency type follows the ends', () => {
    assert.equal(linkType('finish', 'start'), 0);
    assert.equal(linkType('start', 'start'), 1);
    assert.equal(linkType('finish', 'finish'), 2);
    assert.equal(linkType('start', 'finish'), 3);
    for (let type = 0; type < 4; type++) {
        const ends = typeEnds(type);
        assert.equal(linkType(ends.from, ends.to), type);
    }
});

test('targets that cannot be connected give their reason', () => {
    const texts = { reasons: { selfOrFamily: '{0} is family', cycle: 'cycle', groupSuccessor: 'group', notAllowed: 'not allowed' } };
    const targets = { targets: { a: 'selfOrFamily', b: 'cycle' }, numbers: { a: '3' } };
    assert.equal(connectReason(targets, 'a', 0, false, 15, texts), '3 is family');
    assert.equal(connectReason(targets, 'b', 0, false, 15, texts), 'cycle');
    assert.equal(connectReason(targets, 'c', 2, true, 15, texts), 'group');
    assert.equal(connectReason(targets, 'c', 0, true, 15, texts), null);
    assert.equal(connectReason(targets, 'c', 0, false, 11, texts), 'not allowed');
    assert.equal(connectReason(null, 'c', 0, false, 15, texts), null);
});

test('menu keys skip separators and disabled items', () => {
    const entries = [{ name: 'Cut', enabled: false }, { name: 'Copy', enabled: true }, { name: '' }, { name: 'Delete', enabled: true }];
    assert.equal(nextMenuIndex(entries, -1, 1), 1);
    assert.equal(nextMenuIndex(entries, 1, 1), 3);
    assert.equal(nextMenuIndex(entries, 3, 1), 1);
    assert.equal(nextMenuIndex(entries, -1, -1), 3);
});

test('the edges scroll faster the deeper the pointer goes', () => {
    assert.equal(edgeScroll(500, 100, 900), 0);
    assert.equal(edgeScroll(120, 100, 900), -8);
    assert.equal(edgeScroll(90, 100, 900), -16);
    assert.equal(edgeScroll(880, 100, 900), 8);
});

test('day numbers from dates match the C# day numbers', () => {
    assert.equal(dayNumber(2026, 11, 2), day(2026, 11, 2));
    assert.equal(dayNumber(2024, 2, 29), day(2024, 2, 29));
    assert.equal(dayNumber(1, 1, 1), 0);
    assert.deepEqual(dateParts(dayNumber(2027, 1, 4)), dateParts(day(2027, 1, 4)));
});

test('the month grid starts on the week start and holds six weeks', () => {
    const monday = monthGrid(2026, 11, 1);
    const sunday = monthGrid(2026, 11, 0);
    assert.equal(monday.length, 42);
    assert.equal(monday[0], day(2026, 10, 26));
    assert.equal(monday[41], day(2026, 12, 6));
    assert.equal(sunday[0], day(2026, 11, 1));
    assert.equal(weekday(sunday[0]), 0);
});

test('the year and month title fills the year, the month and the month name', () => {
    const texts = { abbreviatedMonthNames: ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'] };
    assert.equal(formatYearMonth('{2} {0}', 2026, 11, texts), 'Nov 2026');
    assert.equal(formatYearMonth('{0}/{1}', 2026, 3, texts), '2026/3');
    assert.equal(formatYearMonth(null, 2027, 1, null), '2027/1');
});

test('edit dates follow the edit pattern and keep its separators', () => {
    assert.equal(formatEditDate(day(2026, 11, 5), { editDatePattern: "yyyy'/'MM'/'dd", datePattern: 'yyyy-MM-dd', dateSeparator: '-' }), '2026/11/05');
    assert.equal(formatEditDate(day(2026, 11, 5), { editDatePattern: "M'/'d'/'yyyy", dateSeparator: '/' }), '11/5/2026');
    assert.equal(formatEditDate(day(2026, 11, 5), { editDatePattern: 'dd.MM.yyyy', dateSeparator: '.' }), '05.11.2026');
});

test('clipboard text splits on tabs and line breaks and reads quoted cells', () => {
    assert.deepEqual(parseClipboard('a\tb\r\nc\td\r\n'), [['a', 'b'], ['c', 'd']]);
    assert.deepEqual(parseClipboard('a\nb\rc'), [['a'], ['b'], ['c']]);
    assert.deepEqual(parseClipboard('"x\ty"\t"line\nbreak"\t"say ""hi"""'), [['x\ty', 'line\nbreak', 'say "hi"']]);
    assert.deepEqual(parseClipboard('a\t\tb'), [['a', '', 'b']]);
    assert.deepEqual(parseClipboard('"open\tcell'), [['"open', 'cell']]);
    assert.deepEqual(parseClipboard('"a"b\tc'), [['"a"b', 'c']]);
    assert.deepEqual(parseClipboard(''), []);
});

test('tab separated text quotes only the cells that need it and reads back the same', () => {
    const rows = [['plain', 'with\ttab'], ['"quoted', 'line\r\nbreak'], ['', 'x']];
    assert.equal(toTsv([['a', 'b']]), 'a\tb\r\n');
    assert.equal(toTsv([['"q"']]), '"""q"""\r\n');
    assert.deepEqual(parseClipboard(toTsv(rows)), rows);
});

test('lists split on every separator and drop empty names', () => {
    assert.deepEqual(splitList(' Kim, Lee;Park ,, ', [',', ';']), ['Kim', 'Lee', 'Park']);
    assert.deepEqual(splitList('Kim,Lee', null), ['Kim', 'Lee']);
    assert.deepEqual(splitList('', [',']), []);
});

test('the next index skips the rows that do not accept', () => {
    const editable = [true, false, false, true, true];
    assert.equal(nextIndex(5, 0, 1, i => editable[i]), 3);
    assert.equal(nextIndex(5, 3, -1, i => editable[i]), 0);
    assert.equal(nextIndex(5, 4, 1, i => editable[i]), -1);
    assert.equal(nextIndex(5, 0, -1, i => editable[i]), -1);
});

test('list items filter by prefix first in any case and width', () => {
    const items = ['Auto', 'Manual', 'Semimanual'];
    assert.deepEqual(filterItems(items, ' ma '), ['Manual', 'Semimanual']);
    assert.deepEqual(filterItems(items, 'ＭＡ'), ['Manual', 'Semimanual']);
    assert.deepEqual(filterItems(items, ''), items);
    assert.deepEqual(filterItems(items, 'x'), []);
});

test('the current item matches the whole text in any case and width', () => {
    assert.equal(currentItem(['Auto', 'Manual'], ' manual '), 1);
    assert.equal(currentItem(['Auto', 'Manual'], 'ＡＵＴＯ'), 0);
    assert.equal(currentItem(['Auto', 'Manual'], 'Man'), -1);
});

test('a canvas that draws the probe pixel can hold the image', () => {
    const pixels = new Map();
    const context = {
        fillStyle: '',
        fillRect(x, y) { pixels.set(`${x},${y}`, this.fillStyle); },
        clearRect(x, y) { pixels.delete(`${x},${y}`); },
        getImageData(x, y) { return { data: pixels.get(`${x},${y}`) === '#010203' ? [1, 2, 3, 255] : [0, 0, 0, 0] }; },
    };
    assert.equal(canDrawAt(context, 99, 49), true);
    assert.equal(pixels.size, 0);
});

test('a canvas beyond the limits of the browser is too large, whether the probe pixel stays empty or reading it throws', () => {
    const context = (getImageData) => ({ fillStyle: '', fillRect() { }, clearRect() { }, getImageData });
    assert.equal(canDrawAt(context(() => ({ data: [0, 0, 0, 0] })), 70000, 0), false);
    assert.equal(canDrawAt(context(() => { throw new Error('NS_ERROR_FAILURE'); }), 70000, 0), false);
});
