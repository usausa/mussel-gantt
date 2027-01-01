import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import {
    band, hiddenRows, shiftRange, clampShift, revealShift, visibleRange, covers, windowFor, anchoredTop,
    weekday, createCalendar, moveDates, moveTo, startDates, finishDates, progressAt, donePosition, formatDate, fill,
    keyName, commandKey, pathPoints, polylineDistance, linkType, typeEnds, allowsType, linksFrom, connectEnd, connectReason, nextMenuIndex, edgeScroll, aimAxis,
    reorderBoundary, reorderLevel, fillTarget, runAt, workingSteps, shiftDates, dragKey, shiftPlace, shiftLink, spanOf, shapeOf, placeEdges, doneEdge, isHeld, nextHold, routeLink, visibleUnits, indicatorSide, parseLinkEnds, linkEdge,
    dateParts, dayNumber, monthGrid, formatYearMonth, formatEditDate, parseClipboard, toTsv, assignedUnits, nextIndex, filterItems, currentItem,
    canDrawAt, createAxis, axisLimits, daysMoved, createTimeCalendar, timeStep, shiftDays, moveTimes, moveTimeTo, shiftTimes, startTimes, finishTimes, newDates, newTimes, snapCell, snapBar,
    timeProgressAt, timeDonePosition, formatDateTime, formatDuration, rowTops, unitTop, rowAtUnit, dayDonePosition, dayProgressAt, dayRangeTimes,
    recountTimes, shiftRangeTimes, dropAmount, dropRange, parseColor, hexColor, exportPaint, exportOpacity, hatchPath, insetBox, GanttView
} from '../../MusselGantt/wwwroot/MusselGantt.js';

const scale = JSON.parse(readFileSync(new URL('./fixtures/scale.json', import.meta.url), 'utf8'));
const limits = scale.limits;
const schedule = JSON.parse(readFileSync(new URL('./fixtures/schedule.json', import.meta.url), 'utf8'));
const hours = JSON.parse(readFileSync(new URL('./fixtures/hours.json', import.meta.url), 'utf8'));
const weekFriday = dayNumber(2026, 11, 6);
const snaps = JSON.parse(readFileSync(new URL('./fixtures/snap.json', import.meta.url), 'utf8'));
const routes = JSON.parse(readFileSync(new URL('./fixtures/route.json', import.meta.url), 'utf8'));
const first = 739914;
const SnapUnit = { minutes: 1, hours: 2, days: 3, weeks: 4, months: 5 };
const at = (dayNumber, hour, minute = 0) => (dayNumber * 1440) + (hour * 60) + minute;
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

test('tall rows move the rows below them and the rows found by position', () => {
    const tops = rowTops('1:3,4:2', 6);

    assert.deepEqual(tops, [0, 1, 4, 5, 6, 8, 9]);
    assert.deepEqual([0, 1, 2, 6, 7, -1].map(row => unitTop(tops, row)), [0, 1, 4, 9, 10, -1]);
    assert.deepEqual([0, 1, 3.9, 4, 7.5, 9, 10.5, -0.5].map(unit => rowAtUnit(tops, unit)), [0, 1, 1, 2, 4, 6, 7, -1]);
    assert.equal(rowTops(undefined, 6), null);
    assert.deepEqual([unitTop(null, 3), rowAtUnit(null, 3.5)], [3, 3]);
});

test('the visible range counts tall rows by their height', () => {
    const range = visibleRange({ top: 56, height: 140, left: 0, width: 240, rowHeight: 28, dayWidth: 24, rows: 6, days: 50, tops: rowTops('1:3,4:2', 6) });

    assert.deepEqual(range, { first: 1, last: 4, dayFirst: 0, dayLast: 9 });
});

test('the drawn window adds a screen of rows and a screen of days', () => {
    const window = windowFor({ first: 30, last: 49, dayFirst: 30, dayLast: 49 });

    assert.deepEqual(window, { first: 10, last: 69, dayFirst: 10, dayLast: 69 });
    assert.ok(covers(window, { first: 30, last: 49, dayFirst: 30, dayLast: 49 }));
    assert.ok(!covers(window, { first: 30, last: 70, dayFirst: 30, dayLast: 49 }));
});

test('the active row keeps its height in the view when the filter changes the rows', () => {
    assert.equal(anchoredTop(3000, 110, 40, 30, 600), 900);
    assert.equal(anchoredTop(900, 40, 110, 30, 600), 3000);
    assert.equal(anchoredTop(3000, 110, 5, 30, 600), 0);
});

test('an active row outside the view comes to the nearest edge and without one the view goes to the top', () => {
    assert.equal(anchoredTop(3000, 50, 40, 30, 600), 1200);
    assert.equal(anchoredTop(0, 100, 40, 30, 600), 630);
    assert.equal(anchoredTop(3000, -1, 40, 30, 600), 1200);
    assert.equal(anchoredTop(3000, 110, -1, 30, 600), 0);
    assert.equal(anchoredTop(3000, -1, -1, 30, 600), 0);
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

test('a connector is there only for the types that can be created from its end', () => {
    assert.deepEqual([0, 1, 2, 3].map(type => allowsType(0b0101, type)), [true, false, true, false]);
    assert.deepEqual([[1, 'start'], [1, 'finish'], [4, 'start'], [4, 'finish'], [2, 'start'], [2, 'finish'], [8, 'start'], [8, 'finish'], [0, 'finish'], [15, 'start']].map(([types, end]) => linksFrom(types, end)),
        [false, true, false, true, true, false, true, false, false, true]);
});

test('a target is taken at its other end when only that end can be connected', () => {
    assert.equal(connectEnd('start', () => true), 'start');
    assert.equal(connectEnd('finish', end => end === 'start'), 'start');
    assert.equal(connectEnd('start', end => end === 'finish'), 'finish');
    assert.equal(connectEnd('finish', () => false), 'finish');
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

test('an edge scrolls only after the pointer has been away from it or moves toward it', () => {
    const away = { ready: false, from: null };
    assert.equal(aimAxis(away, -8, 120, 4), 0);
    assert.equal(aimAxis(away, -4, 130, 4), 0);
    assert.equal(aimAxis(away, 0, 150, 4), 0);
    assert.equal(aimAxis(away, -8, 120, 4), -8);

    const toward = { ready: false, from: null };
    assert.equal(aimAxis(toward, 8, 880, 4), 0);
    assert.equal(aimAxis(toward, 9, 883, 4), 0);
    assert.equal(aimAxis(toward, 10, 884, 4), 10);
    assert.equal(aimAxis(toward, 6, 872, 4), 6);
});

test('the edge aim starts over where the drag does not scroll', () => {
    const aim = { ready: false, from: null };
    assert.equal(aimAxis(aim, 0, 500, 8), 0);
    assert.equal(aimAxis(aim, null, 50, 8), 0);
    assert.equal(aimAxis(aim, -16, 90, 8), 0);
    assert.equal(aimAxis(aim, null, 50, 8), 0);
    assert.equal(aimAxis(aim, -16, 95, 8), 0);
    assert.equal(aimAxis(aim, -16, 88, 8), 0);
    assert.equal(aimAxis(aim, -16, 87, 8), -16);
});

test('the drop line snaps to the nearest row boundary between the first and the last shown boundary', () => {
    assert.equal(reorderBoundary(44, 20, 0, 10), 2);
    assert.equal(reorderBoundary(51, 20, 0, 10), 3);
    assert.equal(reorderBoundary(-30, 20, 1, 10), 1);
    assert.equal(reorderBoundary(500, 20, 0, 10), 10);
});

test('the fill range runs from the selection to the row under the pointer, only up or down', () => {
    const source = { top: 3, bottom: 4 };
    assert.deepEqual(fillTarget(source, 7, 0, 20), { top: 5, bottom: 7, down: true });
    assert.deepEqual(fillTarget(source, 1, 0, 20), { top: 1, bottom: 2, down: false });
    assert.equal(fillTarget(source, 3, 0, 20), null);
    assert.equal(fillTarget(source, 4, 0, 20), null);
});

test('the fill range stops at the first task row and at the limit below', () => {
    const source = { top: 3, bottom: 4 };
    assert.deepEqual(fillTarget(source, -5, 1, 20), { top: 1, bottom: 2, down: false });
    assert.deepEqual(fillTarget(source, 99, 0, 20), { top: 5, bottom: 20, down: true });
    assert.equal(fillTarget(source, 9, 0, 4), null);
    assert.equal(fillTarget({ top: 1, bottom: 1 }, 0, 1, 20), null);
});

test('the drop line takes the level of the row above and goes one level in below an expanded group', () => {
    assert.equal(reorderLevel(1, false), 0);
    assert.equal(reorderLevel(1, true), 1);
    assert.equal(reorderLevel(3, false), 2);
    assert.equal(reorderLevel(3, true), 3);
});

test('the visible rows start at the first row that shows at least half of itself', () => {
    assert.deepEqual(visibleUnits(0, 280, 28), [0, 10]);
    assert.deepEqual(visibleUnits(13, 280, 28), [0, 11]);
    assert.deepEqual(visibleUnits(14, 280, 28), [1, 11]);
    assert.deepEqual(visibleUnits(56, 0, 28), [2, 2]);
});

test('the indicator points to the side where the whole bar is out of view', () => {
    assert.equal(indicatorSide(0, 40, 100, 300), 'left');
    assert.equal(indicatorSide(60, 100, 100, 300), 'left');
    assert.equal(indicatorSide(60, 101, 100, 300), null);
    assert.equal(indicatorSide(150, 200, 100, 300), null);
    assert.equal(indicatorSide(0, 400, 100, 300), null);
    assert.equal(indicatorSide(299, 340, 100, 300), null);
    assert.equal(indicatorSide(300, 340, 100, 300), 'right');
    assert.equal(indicatorSide(500, 540, 100, 300), 'right');
    assert.equal(indicatorSide(0, 40, 100, 100), null);
});

test('the linked rows out of view are counted by the edge they are behind', () => {
    const ends = parseLinkEnds(JSON.stringify({
        active: { row: 10, left: 100, name: 'active' },
        others: [
            { row: 2, left: 20, name: 'far', path: 'M50 50H62V210H100' },
            { row: 5, left: 40, name: 'near', path: 'M70 110H82V210H100' },
            { row: 30, left: 200, name: 'below', path: 'M140 210H152V610H200' }
        ]
    }));
    const top = x => x * 20;
    const bottom = x => (x + 1) * 20;

    assert.deepEqual(linkEdge(ends, 'up', 150, top, bottom), { row: 5, left: 40, x: 82, names: ['near', 'far'] });
    assert.deepEqual(linkEdge(ends, 'up', 119, top, bottom), { row: 2, left: 20, x: 62, names: ['far'] });
    assert.deepEqual(linkEdge(ends, 'up', 120, top, bottom).names, ['near', 'far']);
    assert.equal(linkEdge(ends, 'up', 59, top, bottom), null);
    assert.deepEqual(linkEdge(ends, 'down', 600, top, bottom), { row: 30, left: 200, x: 152, names: ['below'] });
    assert.equal(linkEdge(ends, 'down', 601, top, bottom), null);
});

test('the active task counts when it is out of view and takes the line that crosses the edge', () => {
    const ends = parseLinkEnds(JSON.stringify({
        active: { row: 10, left: 100, name: 'active' },
        others: [
            { row: 2, left: 20, name: 'above', path: 'M50 50H62V210H100' },
            { row: 30, left: 200, name: 'below', path: 'M140 210H152V610H200' }
        ]
    }));
    const top = x => x * 20;
    const bottom = x => (x + 1) * 20;

    assert.deepEqual(linkEdge(ends, 'up', 400, top, bottom), { row: 10, left: 100, x: 152, names: ['active', 'above'] });
    assert.deepEqual(linkEdge(ends, 'up', 700, top, bottom), { row: 30, left: 200, x: 152, names: ['below', 'active', 'above'] });
    assert.equal(parseLinkEnds(''), null);
});

test('the run that holds a row is found in the sorted runs', () => {
    const refused = [{ from: 1, to: 3, reason: 'inside' }, { from: 6, to: 6, reason: 'linked' }, { from: 8, to: 12, reason: 'cycle' }];
    const reason = row => runAt(refused, row)?.reason ?? null;
    assert.equal(reason(-1), null);
    assert.equal(reason(0), null);
    assert.equal(reason(1), 'inside');
    assert.equal(reason(3), 'inside');
    assert.equal(reason(4), null);
    assert.equal(reason(6), 'linked');
    assert.equal(reason(7), null);
    assert.equal(reason(8), 'cycle');
    assert.equal(reason(12), 'cycle');
    assert.equal(reason(13), null);
    assert.equal(runAt([], 0), null);
    assert.equal(runAt(undefined, 0), null);
});

test('a dragged bar asks for its shadows by the moved end, the row and the Alt key and not at its own place', () => {
    const task = { start: 10, finish: 14, row: 3 };
    assert.equal(dragKey(task, 10, 14, 3, 'move', false), null);
    assert.equal(dragKey(task, 10, 14, 3, 'finish', true), null);
    const moved = dragKey(task, 12, 16, 3, 'move', false);
    assert.equal(dragKey(task, 12, 18, 3, 'move', false), moved);
    assert.notEqual(dragKey(task, 13, 17, 3, 'move', false), moved);
    assert.notEqual(dragKey(task, 12, 16, 5, 'move', false), moved);
    assert.notEqual(dragKey(task, 12, 16, 3, 'move', true), moved);
    assert.notEqual(dragKey(task, 10, 14, 5, 'move', false), null);
    assert.notEqual(dragKey(task, 10, 16, 3, 'finish', false), dragKey(task, 10, 17, 3, 'finish', false));
});

test('the place of an answer follows the origin and the day width of the timeline', () => {
    const place = { id: 'a', left: 120, right: 200, done: 150 };
    const from = { origin: 100, dayWidth: 40 };
    assert.deepEqual(shiftPlace(place, from, createAxis(100, 40)), place);
    assert.deepEqual(shiftPlace(place, from, createAxis(97, 40)), { id: 'a', left: 240, right: 320, done: 270 });
    assert.deepEqual(shiftPlace(place, from, createAxis(101, 20)), { id: 'a', left: 40, right: 80, done: 55 });
    assert.deepEqual(shiftPlace(place, { origin: 100, dayWidth: 40.004 }, createAxis(100, 40)), place);
    assert.deepEqual(shiftLink({ from: 'a', to: 'b', fromX: 200, toX: 240 }, from, createAxis(97, 40)), { from: 'a', to: 'b', fromX: 320, toX: 360 });
});

test('a task of one day is a dot unless it is a group or the view draws a bar', () => {
    const [bar, dot, diamond] = [0, 1, 2];
    assert.equal(shapeOf({}, 10, 10, false), dot);
    assert.equal(shapeOf({}, 10, 11, false), bar);
    assert.equal(shapeOf({}, 10, 10, true), bar);
    assert.equal(shapeOf({ group: true }, 10, 10, false), bar);
    assert.equal(shapeOf({ milestone: true }, 10, 10, false), diamond);
    assert.equal(shapeOf({}, 10, 10, false, true), bar);
    assert.equal(shapeOf({ milestone: true }, 10, 10, false, true), diamond);
});

test('a dot and a diamond have the edges of their day and in the hour view their time', () => {
    for (const shape of [1, 2]) {
        assert.deepEqual(placeEdges({ shape, left: 111, right: 129 }, false, 40), [100, 140]);
        assert.deepEqual(placeEdges({ shape, left: 111, right: 129 }, false, 6), [117, 123]);
        assert.deepEqual(placeEdges({ shape, left: 111, right: 129 }, true, 960), [120, 120]);
    }

    assert.deepEqual(placeEdges({ shape: 0, left: 111, right: 129 }, false, 40), [111, 129]);
});

test('the done part of a dot ends at its share of the dot', () => {
    assert.equal(doneEdge({ shape: 1, left: 100, right: 120, done: 100, progress: 25 }), 105);
    assert.equal(doneEdge({ shape: 0, left: 100, right: 180, done: 130, progress: 25 }), 130);
});

test('a bar that stops is held on the side it cannot reach', () => {
    const right = nextHold(null, 100, 160, { dates: 'a' });
    assert.deepEqual(right, { dates: 'a', side: 1, at: 160 });
    assert.deepEqual([-40, 100, 159, 160, 200].map(asked => isHeld(right, asked)), [true, true, true, false, false]);
    const left = nextHold(null, 300, 160, { dates: 'b' });
    assert.deepEqual(left, { dates: 'b', side: -1, at: 160 });
    assert.deepEqual([120, 160, 161, 400].map(asked => isHeld(left, asked)), [false, false, true, true]);
    assert.equal(isHeld(null, 100), false);
});

test('the next answer moves or releases the hold only on its own side', () => {
    const held = nextHold(null, 100, 160, { dates: 'a' });
    assert.deepEqual(nextHold(held, 120, 140, { dates: 'b' }), { dates: 'b', side: 1, at: 140 });
    assert.equal(nextHold(held, 120, 120.04, { dates: 'b' }), null);
    assert.equal(nextHold(held, 200, 200, { dates: 'b' }), held);
    assert.equal(nextHold(null, 200, 200, { dates: 'b' }), null);
});

test('the line between two shadows has the route the view draws', () => {
    assert.equal(routes.lines.length, 144);
    for (const [x1, y1, exitRight, x2, y2, enterLeft, rowHeight, path] of routes.lines) {
        assert.equal(routeLink(x1, y1, exitRight, x2, y2, enterLeft, rowHeight), path, JSON.stringify([x1, y1, exitRight, x2, y2, enterLeft]));
    }
});

test('the moved bars shift by the working days the grabbed bar moved and keep their working days', () => {
    const calendar = createCalendar({ off: [0, 6], days: [day(2026, 11, 11), 1] });
    assert.equal(workingSteps(calendar, day(2026, 11, 2), day(2026, 11, 9)), 5);
    assert.equal(workingSteps(calendar, day(2026, 11, 9), day(2026, 11, 2)), -5);
    assert.equal(workingSteps(calendar, day(2026, 11, 9), day(2026, 11, 13)), 3);
    assert.equal(workingSteps(calendar, day(2026, 11, 6), day(2026, 11, 6)), 0);
    const task = { start: day(2026, 11, 4), finish: day(2026, 11, 5) };
    assert.deepEqual(shiftDates(calendar, task, 3, 99, false), { start: day(2026, 11, 9), finish: day(2026, 11, 10) });
    assert.deepEqual(shiftDates(calendar, task, 4, 99, false), { start: day(2026, 11, 10), finish: day(2026, 11, 12) });
    assert.deepEqual(shiftDates(calendar, task, -2, 99, false), { start: day(2026, 11, 2), finish: day(2026, 11, 3) });
    assert.deepEqual(shiftDates(calendar, { start: day(2026, 11, 7), finish: day(2026, 11, 9) }, 0, 99, false), { start: day(2026, 11, 7), finish: day(2026, 11, 9) });
    assert.deepEqual(shiftDates(calendar, { ...task, milestone: true, finish: task.start }, 4, 99, false), { start: day(2026, 11, 10), finish: day(2026, 11, 10) });
    assert.deepEqual(shiftDates(calendar, { group: true, start: day(2026, 11, 2), finish: day(2026, 11, 6) }, 4, 99, false), { start: day(2026, 11, 6), finish: day(2026, 11, 10) });
    assert.deepEqual(shiftDates(calendar, task, 3, 6, true), { start: day(2026, 11, 10), finish: day(2026, 11, 11) });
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
    const names = (text, separators) => [...assignedUnits(text, separators, []).keys()];
    assert.deepEqual(names(' Kim, Lee;Park ,, ', [',', ';']), ['KIM', 'LEE', 'PARK']);
    assert.deepEqual(names('Kim,Lee', null), ['KIM', 'LEE']);
    assert.deepEqual(names('', [',']), []);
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

test('the checked resources keep the units written after their names', () => {
    const units = assignedUnits('kim[50%]; Team [A], Park［30％］, Kim, Lee', [',', ';'], ['Kim', 'Lee', 'Team [A]', 'Park']);
    assert.deepEqual([...units], [['KIM', '[50%]'], ['TEAM [A]', ''], ['PARK', '［30％］'], ['LEE', '']]);
    assert.deepEqual([...assignedUnits('Team [A][200%]', [','], ['Team [A]'])], [['TEAM [A]', '[200%]']]);
    assert.deepEqual([...assignedUnits('[50%]', [','], [])], [['[50%]', '']]);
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

test('hex and rgb colors are read with their alpha', () => {
    assert.deepEqual(parseColor('#ABC'), { r: 170, g: 187, b: 204, a: 1 });
    assert.deepEqual(parseColor('#11223380'), { r: 17, g: 34, b: 51, a: 128 / 255 });
    assert.deepEqual(parseColor('rgb(154, 103, 0)'), { r: 154, g: 103, b: 0, a: 1 });
    assert.deepEqual(parseColor('rgba(10, 20, 30, 0.5)'), { r: 10, g: 20, b: 30, a: 0.5 });
    assert.deepEqual(parseColor('rgb(10 20 30 / 25%)'), { r: 10, g: 20, b: 30, a: 0.25 });
    assert.deepEqual(parseColor('rgb(300, -5, 0)'), { r: 255, g: 0, b: 0, a: 1 });
    assert.deepEqual(parseColor(' Transparent '), { r: 0, g: 0, b: 0, a: 0 });
});

test('colors that are not hex or rgb are left to the browser', () => {
    for (const value of ['oklch(0.5 0.1 200)', 'color(srgb 1 0 0)', 'red', '#12345', 'rgb(1, 2)', 'rgb(a, b, c)', '']) {
        assert.equal(parseColor(value), null, value);
    }
});

test('a hex color rounds and limits its channels', () => {
    assert.equal(hexColor({ r: 255.4, g: -3, b: 127.5 }), '#FF0080');
});

test('an exported paint is a hex color with its alpha as the opacity', () => {
    const read = value => parseColor(value) ?? (value.startsWith('oklch(') ? { r: 31.4, g: 120, b: 255, a: 0.12 } : null);
    assert.deepEqual(exportPaint('rgb(154, 103, 0)', '', read), { value: '#9A6700', opacity: 1 });
    assert.deepEqual(exportPaint('oklch(0.58 0.16 255 / 0.12)', '', read), { value: '#1F78FF', opacity: 0.12 });
    assert.deepEqual(exportPaint('currentcolor', 'rgba(255, 0, 0, 0.5)', read), { value: '#FF0000', opacity: 0.5 });
    assert.deepEqual(exportPaint('rgba(0, 0, 0, 0)', '', read), { value: 'none', opacity: 1 });
});

test('paints that are not colors are exported as they are', () => {
    const read = () => {
        throw new Error('The paint was read as a color.');
    };
    for (const value of ['none', 'url(#hatch)', 'context-stroke', '']) {
        assert.deepEqual(exportPaint(value, '', read), { value, opacity: 1 });
    }

    assert.deepEqual(exportPaint('unknown(1)', '', () => null), { value: 'unknown(1)', opacity: 1 });
});

test('an exported opacity keeps three decimals', () => {
    assert.equal(exportOpacity(1), '1');
    assert.equal(exportOpacity(0.12 * 0.5), '0.06');
    assert.equal(exportOpacity(31 / 255), '0.122');
});

test('hatch stripes repeat across the box at the tile width', () => {
    const identity = { a: 1, b: 0, c: 0, d: 1, e: 0, f: 0 };
    assert.equal(hatchPath({ x: 0, y: 0, width: 12, height: 6 }, identity, identity, { x: 0, width: 6 }, { x: 0, width: 3 }), 'M0,0L3,0L3,6L0,6ZM6,0L9,0L9,6L6,6Z');
});

test('hatch stripes follow the pattern transform and the element transform', () => {
    const toPattern = { a: 0, b: -1, c: 1, d: 0, e: 0, f: 0 };
    const fromPattern = { a: 0, b: 1, c: -1, d: 0, e: 10, f: 20 };
    assert.equal(hatchPath({ x: 0, y: 0, width: 6, height: 12 }, toPattern, fromPattern, { x: 0, width: 6 }, { x: 0, width: 3 }), 'M16,20L16,23L10,23L10,20ZM16,26L16,29L10,29L10,26Z');
});

test('hatch stripes start from the tile offset and are cut at the box edges', () => {
    const identity = { a: 1, b: 0, c: 0, d: 1, e: 0, f: 0 };
    assert.equal(hatchPath({ x: 0, y: 0, width: 12, height: 6 }, identity, identity, { x: -1, width: 6 }, { x: 0, width: 3 }), 'M0,0L2,0L2,6L0,6ZM5,0L8,0L8,6L5,6ZM11,0L12,0L12,6L11,6Z');
});

test('an empty stripe or a box that is not finite draws no hatch', () => {
    const identity = { a: 1, b: 0, c: 0, d: 1, e: 0, f: 0 };
    assert.equal(hatchPath({ x: 0, y: 0, width: 12, height: 6 }, identity, identity, { x: 0, width: 6 }, { x: 0, width: 0 }), '');
    assert.equal(hatchPath({ x: 0, y: 0, width: Infinity, height: 6 }, identity, identity, { x: 0, width: 6 }, { x: 0, width: 3 }), '');
    assert.equal(hatchPath({ x: 0, y: 0, width: 12, height: 6 }, { ...identity, a: NaN }, identity, { x: 0, width: 6 }, { x: 0, width: 3 }), '');
});

test('an inset clip is the box less its insets', () => {
    const box = { x: 10, y: 20, width: 40, height: 16 };
    assert.deepEqual(insetBox('inset(0px 50% 0px 0px)', box), { x: 10, y: 20, width: 20, height: 16 });
    assert.deepEqual(insetBox('inset(0px 25% 0px 50%)', box), { x: 30, y: 20, width: 10, height: 16 });
    assert.deepEqual(insetBox('inset(2px 10%)', box), { x: 14, y: 22, width: 32, height: 12 });
    assert.deepEqual(insetBox('inset(1px 2px 3px)', box), { x: 12, y: 21, width: 36, height: 12 });
    assert.deepEqual(insetBox('inset(4px)', box), { x: 14, y: 24, width: 32, height: 8 });
});

test('insets wider than the box leave an empty clip', () => {
    assert.deepEqual(insetBox('inset(0px 60% 0px 50%)', { x: 10, y: 20, width: 40, height: 16 }), { x: 30, y: 20, width: 0, height: 16 });
});

test('insets that are not plain lengths are left as they are', () => {
    for (const value of ['inset(0px calc(50% + 1px) 0px 0px)', 'inset(0px 50% round 2px)', 'inset(1px 2px 3px 4px 5px)', 'inset()', 'inset(1em)', 'inset(0px 50% 0px 0px) border-box', 'circle(50%)']) {
        assert.equal(insetBox(value, { x: 10, y: 20, width: 40, height: 16 }), null, value);
    }
});

test('working minutes, working days and snaps match the C# calendar in minutes', () => {
    for (const item of hours.calendars) {
        const calendar = createTimeCalendar(item.calendar);
        for (const [time, work, days, start, finish, point] of item.times) {
            assert.equal(calendar.work(time), work, `${item.name} work ${time}`);
            assert.ok(Math.abs(calendar.days(time) - days) < 1e-6, `${item.name} days ${time}`);
            assert.equal(calendar.snap(time, 'start'), start, `${item.name} start ${time}`);
            assert.equal(calendar.snap(time, 'finish'), finish, `${item.name} finish ${time}`);
            assert.equal(calendar.snap(time, 'point'), point, `${item.name} point ${time}`);
        }
    }
});

test('the places without the days off match the C# axis', () => {
    for (const item of hours.calendars) {
        const calendar = createTimeCalendar(item.calendar);
        for (const [origin, time, hidden, x, left, right, center] of item.places) {
            const axis = createAxis(origin, 40, calendar);
            const day = Math.floor(time / 1440);
            const message = `${item.name} from ${origin} at ${time}`;
            assert.equal(axis.hides(day), hidden === 1, message);
            assert.ok(Math.abs(axis.x(time / 1440) - x) < 1e-5, message);
            assert.deepEqual([axis.x(day), axis.x(day + 1), axis.x(day + 0.5)], [left, right, center], message);
        }

        for (const [origin, index, day] of item.shownDays) {
            const axis = createAxis(origin, 40, calendar);
            const message = `${item.name} from ${origin} at ${index}`;
            assert.equal(axis.at(index * 40), day, message);
            assert.equal(axis.at((index + 1) * 40, true), day + 1, message);
            assert.equal(axis.at((index * 40) + 10), day + 0.25, message);
        }
    }
});

test('an edge moves over the days off as if they were not there', () => {
    const [friday, saturday, sunday, monday] = [weekFriday, weekFriday + 1, weekFriday + 2, weekFriday + 3];
    const axis = createAxis(friday - 4, 40, createTimeCalendar({ off: [0, 6] }));
    assert.deepEqual([axis.x(friday), axis.x(saturday), axis.x(sunday + 0.5), axis.x(monday)], [160, 200, 200, 200]);

    assert.deepEqual([-1, 0, 1, 5].map(x => axis.stepped(friday, x)), [-1, 0, 3, 7]);
    assert.deepEqual([-1, 0, 1, 2].map(x => axis.stepped(saturday, x)), [-1, 0, 2, 3]);
    assert.deepEqual([axis.moved(friday, 60), axis.moved(saturday, -20, true), axis.moved(saturday, 0, true)], [3.5, -0.5, 0]);
    assert.deepEqual([axis.moved(friday, 40), axis.moved(saturday, -40, true), axis.moved(friday, 40, true)], [3, -1, 1]);

    assert.deepEqual([50, 61, -30].map(dx => daysMoved(axis, friday, dx)), [3, 4, -1]);
    const coarse = createAxis(friday - 4, 5, axis.shown);
    assert.deepEqual([10, 14, 25, -14].map(dx => daysMoved(coarse, friday, dx)), [0, 7, 7, -7]);
});

test('a place without the days off is found again at every width', () => {
    const calendar = createTimeCalendar({ off: [0, 6] });
    for (const width of [0.1, 0.7, 2.3, 7.1, 23.9, 44.7]) {
        const axis = createAxis(weekFriday - 4, width, calendar);
        for (let index = 0; index < 400; index++) {
            const day = calendar.dayAt(calendar.daysBefore(weekFriday - 4) + index);
            assert.equal(axis.at(axis.x(day)), day, `${index} at ${width}`);
            assert.equal(axis.at(axis.x(day + 1), true), day + 1, `${index} at ${width} from the end`);
        }
    }
});

test('a place outside the calendar without the days off stays in it', () => {
    const calendar = createTimeCalendar({ off: [0, 6] });
    const axis = createAxis(0, 40, calendar);
    assert.equal(axis.x(-5), 0);
    assert.equal(axis.at(-400), 0);
    const last = calendar.dayAt(Number.MAX_SAFE_INTEGER);
    assert.equal(calendar.dayAt(calendar.daysBefore(last + 100)), last);
});

test('an edge on a day off stays there until it moves', () => {
    const axis = createAxis(weekFriday - 4, 40, createTimeCalendar({ off: [0, 6] }));
    assert.equal(axis.moved(weekFriday + 1, 0), 0);
    assert.equal(axis.moved(weekFriday + 2, 0, true), 0);
});

test('a bar on a day off only stands on both sides of its boundary', () => {
    const calendar = createTimeCalendar({ off: [0, 6] });
    assert.deepEqual(spanOf(createAxis(weekFriday, 40, calendar), 40, 40), [39, 41]);
    assert.deepEqual(spanOf(createAxis(weekFriday, 40, calendar), 40, 40.5), [40, 40.5]);
    assert.deepEqual(spanOf(createAxis(weekFriday, 40), 40, 40), [40, 40]);
});

test('a place moves by the shown days when the timeline starts earlier', () => {
    const calendar = createTimeCalendar({ off: [0, 6] });
    const place = { id: 'a', left: 40, right: 80, done: 60 };
    assert.deepEqual(shiftPlace(place, createAxis(weekFriday, 40, calendar), createAxis(weekFriday - 7, 40, calendar)), { id: 'a', left: 240, right: 280, done: 260 });
});

test('a week without its days off needs wider days for the same scale', () => {
    const axis = createAxis(100, 40, createTimeCalendar({ off: [0, 6] }));
    assert.deepEqual(axisLimits([20, 5, 1], axis, 0), [20, 7, 1.4]);
    assert.deepEqual(axisLimits([2304, 576, 20, 5, 1], axis, 2), [2304, 576, 20, 7, 1.4]);
    assert.deepEqual(axisLimits([20, 5, 1], createAxis(100, 40), 0), [20, 5, 1]);
});

test('adding working days and working minutes matches the C# calendar', () => {
    for (const item of hours.calendars) {
        const calendar = createTimeCalendar(item.calendar);
        for (const [time, days, side, expected] of item.adds) {
            assert.equal(calendar.addDays(time, days, hours.sides[side]), expected, `${item.name} ${time} ${days} days ${hours.sides[side]}`);
        }

        for (const [time, minutes, side, expected] of item.works) {
            assert.equal(calendar.addWork(time, minutes, hours.sides[side]), expected, `${item.name} ${time} ${minutes} minutes ${hours.sides[side]}`);
        }
    }
});

test('moving in minutes keeps the working days like the C# code', () => {
    for (const item of hours.calendars) {
        const calendar = createTimeCalendar(item.calendar);
        for (const [start, finish, to, expected] of item.moves) {
            assert.equal(moveTimeTo(calendar, { start, finish }, to).finish, expected, `${item.name} ${start}-${finish} to ${to}`);
        }
    }
});

test('a task shorter than a minute of a shorter day finishes at its start', () => {
    const weekday = [480, 720, 780, 1020];
    const calendar = createTimeCalendar({ weekTimes: [[], weekday, weekday, weekday, weekday, weekday, [540, 720]] });
    const monday = day(2026, 11, 2);
    const saturday = day(2026, 11, 7);
    assert.deepEqual(moveTimeTo(calendar, { start: at(monday, 8), finish: at(monday, 8, 1) }, at(saturday, 9)), { start: at(saturday, 9), finish: at(saturday, 9) });
});

test('the done edge in minutes matches the C# bars', () => {
    for (const item of hours.calendars) {
        const calendar = createTimeCalendar(item.calendar);
        for (const [start, finish, progress, expected] of item.done) {
            assert.ok(Math.abs(timeDonePosition(calendar, { start, finish }, progress) - expected) < 1e-6, `${item.name} ${start}-${finish} ${progress}%`);
        }
    }
});

test('the done edge of a bar with times in the day precision matches the C# bars', () => {
    for (const item of hours.calendars) {
        const calendar = createTimeCalendar(item.calendar);
        for (const [start, finish, progress, expected] of item.dayDone) {
            const task = { start: Math.floor(start / 1440), finish: (finish % 1440 === 0) ? (finish / 1440) - 1 : Math.floor(finish / 1440) };
            const position = dayDonePosition(calendar, task, [start, finish], progress);
            assert.ok(Math.abs(position - expected) < 1e-6, `${item.name} ${start}-${finish} ${progress}%`);
            if ((progress > 0) && (progress < 100)) {
                assert.equal(dayProgressAt(calendar, task, [start, finish], position), progress, `${item.name} ${start}-${finish} ${progress}% back`);
            }
        }
    }
});

test('a bar dropped on a row with another calendar keeps its working days like the commit', () => {
    for (const item of hours.recounts) {
        const before = createTimeCalendar(item.before);
        const after = createTimeCalendar(item.after);
        for (const [start, finish, movedStart, movedFinish] of item.rows) {
            assert.deepEqual(recountTimes(before, after, start, finish), [movedStart, movedFinish], `${item.name} ${start}-${finish}`);
        }
    }
});

test('the times of a dragged range in the day precision follow the commit', () => {
    const calendar = createTimeCalendar();
    const monday = day(2026, 11, 2);
    const task = { start: monday, finish: monday + 1, times: [at(monday, 8), at(monday + 1, 12)] };
    assert.deepEqual(dayRangeTimes(calendar, task, monday, monday + 1, 'move', false), [at(monday, 8), at(monday + 1, 12)]);
    assert.deepEqual(dayRangeTimes(calendar, task, monday + 2, monday + 3, 'move', false), [at(monday + 2, 8), at(monday + 3, 12)]);
    assert.deepEqual(dayRangeTimes(calendar, task, monday, monday + 2, 'finish', false), [at(monday, 8), at(monday + 2, 17)]);
    assert.deepEqual(dayRangeTimes(calendar, task, monday + 1, monday + 1, 'start', false), [at(monday + 1, 8), at(monday + 1, 12)]);
    assert.deepEqual(dayRangeTimes(calendar, task, monday + 5, monday + 6, 'move', true), [at(monday + 5, 8), at(monday + 6, 12)]);
    assert.deepEqual(dayRangeTimes(calendar, null, monday, monday + 1), [at(monday, 8), at(monday + 1, 17)]);
});

test('a bar moved in the day precision keeps its time of day and the bars moved with it shift by working days like the commit', () => {
    for (const item of hours.calendars) {
        const calendar = createTimeCalendar(item.calendar);
        for (const [start, finish, days, movedStart, movedFinish] of item.dayMoves) {
            const task = { start: Math.floor(start / 1440), finish: (finish % 1440 === 0) && (finish > start) ? (finish / 1440) - 1 : Math.floor(finish / 1440), times: [start, finish] };
            assert.deepEqual(dayRangeTimes(calendar, task, task.start + days, task.finish + days, 'move', false), [movedStart, movedFinish], `${item.name} ${start}-${finish} ${days} days`);
        }

        for (const [start, finish, steps, movedStart, movedFinish] of item.dayShifts) {
            assert.deepEqual(shiftRangeTimes(calendar, [start, finish], steps), [movedStart, movedFinish], `${item.name} ${start}-${finish} ${steps} steps`);
        }
    }
});

test('date times and durations are written like the table cells', () => {
    for (const item of hours.texts) {
        for (const [time, end, expected] of item.clocks) {
            assert.equal(formatDateTime(time, end, item.texts), expected, `${item.culture} ${time} ${end}`);
        }

        for (const [value, unit, expected] of item.durations) {
            assert.equal(formatDuration(value, unit, item.texts), expected, `${item.culture} ${value} ${unit}`);
        }
    }
});

test('the snap unit follows the hour bands and the text size', () => {
    assert.equal(timeStep(2304, 12), 15);
    assert.equal(timeStep(2303, 12), 60);
    assert.equal(timeStep(576, 12), 60);
    assert.equal(timeStep(575, 12), 0);
    assert.equal(timeStep(2304, 24), 60);
});

test('zooming out of the hour bands hides the rows whose unit changes', () => {
    const limits = [2304, 576, 20, 6, 1.5];
    assert.deepEqual(hiddenRows(2400, 1000, limits, 2), { lower: true, upper: true });
    assert.deepEqual(hiddenRows(1000, 500, limits, 2), { lower: true, upper: true });
    assert.deepEqual(hiddenRows(100, 15, limits, 2), { lower: true, upper: false });
    assert.deepEqual(hiddenRows(500, 100, limits, 2), { lower: false, upper: false });
});

test('a bar moved in hours lands its start on working time and keeps its working days', () => {
    const calendar = createTimeCalendar(null);
    const task = { start: at(first, 8), finish: at(first, 17) };
    assert.deepEqual(moveTimes(calendar, task, at(first, 17, 30), false), { start: at(first + 1, 8), finish: at(first + 1, 17) });
    assert.deepEqual(moveTimes(calendar, task, at(first + 1, 7), false), { start: at(first + 1, 8), finish: at(first + 1, 17) });
    assert.deepEqual(moveTimes(calendar, task, at(first, 10), false), { start: at(first, 10), finish: at(first + 1, 10) });
    assert.deepEqual(moveTimes(calendar, task, at(first, 18), true), { start: at(first, 18), finish: at(first + 1, 3) });
    assert.deepEqual(moveTimes(calendar, { ...task, milestone: true }, at(first, 17), false), { start: at(first, 17), finish: at(first, 17) });
    assert.deepEqual(moveTimes(calendar, { ...task, group: true }, at(first + 4, 18), false), { start: at(first + 7, 8), finish: at(first + 7, 17) });
});

test('the other bars shift in hours by the working minutes of the grabbed bar', () => {
    const calendar = createTimeCalendar(null);
    const task = { start: at(first, 15), finish: at(first + 1, 10) };
    assert.deepEqual(shiftTimes(calendar, task, 120, 0, false), { start: at(first + 1, 8), finish: at(first + 1, 12) });
    assert.deepEqual(shiftTimes(calendar, task, 0, 0, false), task);
    assert.deepEqual(shiftTimes(calendar, task, 0, 90, true), { start: at(first, 16, 30), finish: at(first + 1, 11, 30) });
});

test('a day move in hours keeps the time of day and skips the days off', () => {
    const calendar = createTimeCalendar(null);
    assert.equal(shiftDays(calendar, at(first + 4, 10), 1, false, false), at(first + 7, 10));
    assert.equal(shiftDays(calendar, at(first + 7, 10), -1, false, false), at(first + 4, 10));
    assert.equal(shiftDays(calendar, at(first + 4, 10), 1, false, true), at(first + 5, 10));
    const nights = createTimeCalendar(hours.calendars.find(x => x.name === 'nights').calendar);
    assert.equal(shiftDays(nights, at(first + 5, 0), 1, true, false), at(first + 8, 0));
});

test('the ends in hours land on working time and stay one step apart', () => {
    const calendar = createTimeCalendar(null);
    const task = { start: at(first, 8), finish: at(first, 17) };
    assert.deepEqual(startTimes(calendar, task, at(first, 16, 30), false, 60), { start: at(first, 16), finish: task.finish });
    assert.deepEqual(startTimes(calendar, task, at(first, 12, 30), false, 60), { start: at(first, 13), finish: task.finish });
    assert.deepEqual(startTimes(calendar, task, at(first - 3, 10), false, 0), { start: at(first - 3, 10), finish: task.finish });
    assert.deepEqual(finishTimes(calendar, task, at(first, 9), false, 60), { start: task.start, finish: at(first, 9) });
    assert.deepEqual(finishTimes(calendar, task, at(first, 7), false, 60), { start: task.start, finish: at(first, 9) });
    assert.deepEqual(finishTimes(calendar, task, at(first, 9), false, 0), { start: task.start, finish: at(first, 17) });
    assert.deepEqual(finishTimes(calendar, task, at(first, 7), true, 60), { start: task.start, finish: at(first, 9) });
});

test('a task drawn in hours covers the cells under the pointer on working time', () => {
    const calendar = createTimeCalendar(null);
    const cell = (start, minutes) => ({ start, finish: start + minutes });
    assert.deepEqual(newTimes(calendar, cell(at(first, 10), 60), cell(at(first, 8), 60), false), { start: at(first, 8), finish: at(first, 11) });
    assert.deepEqual(newTimes(calendar, cell(at(first + 5, 10), 60), cell(at(first + 5, 12), 60), false), { start: at(first + 7, 8), finish: at(first + 7, 9) });
    assert.deepEqual(newTimes(calendar, cell(at(first, 0), 1440), cell(at(first + 1, 0), 1440), false), { start: at(first, 8), finish: at(first + 1, 17) });
    assert.deepEqual(newTimes(calendar, cell(at(first + 5, 0), 2880), cell(at(first + 5, 0), 2880), false), { start: at(first + 7, 8), finish: at(first + 7, 17) });
    assert.deepEqual(newTimes(calendar, cell(at(first + 5, 10), 60), cell(at(first + 5, 12), 60), true), { start: at(first + 5, 10), finish: at(first + 5, 13) });
});

test('a task drawn in days covers the working days of the cells under the pointer', () => {
    const calendar = createCalendar(null);
    assert.deepEqual(newDates(calendar, { start: first + 2, finish: first + 3 }, { start: first, finish: first + 1 }, false), { start: first, finish: first + 2 });
    assert.deepEqual(newDates(calendar, { start: first + 7, finish: first + 14 }, { start: first, finish: first + 7 }, false), { start: first, finish: first + 11 });
    assert.deepEqual(newDates(calendar, { start: first + 5, finish: first + 6 }, { start: first + 6, finish: first + 7 }, false), { start: first + 7, finish: first + 7 });
    assert.deepEqual(newDates(calendar, { start: first + 5, finish: first + 6 }, { start: first + 6, finish: first + 7 }, true), { start: first + 5, finish: first + 6 });
});

test('the cells of a snap match the calendar', () => {
    for (const [unit, count, weekStart, hourly, value, start, finish] of snaps.cells) {
        assert.deepEqual(snapCell(value, { unit, count, weekStart }, hourly === 1), { start, finish }, `unit ${unit} count ${count} week start ${weekStart} value ${value}`);
    }
});

test('a bar moved with a snap starts on the nearest boundary and keeps its working days', () => {
    const calendars = { day: createCalendar(null) };
    const task = { start: first + 2, finish: first + 4 };
    const move = (delta, unit, count, alt = false) => snapBar(calendars, task, 'move', delta, { unit, count, weekStart: 1 }, false, alt);
    assert.deepEqual(move(0.4, SnapUnit.days, 1), { start: first + 2, finish: first + 4 });
    assert.deepEqual(move(0.5, SnapUnit.days, 1), { start: first + 3, finish: first + 7 });
    assert.deepEqual(move(3, SnapUnit.days, 1), { start: first + 7, finish: first + 9 });
    assert.deepEqual(move(-3, SnapUnit.days, 1), { start: first - 3, finish: first + 1 });
    assert.deepEqual(move(3, SnapUnit.days, 1, true), { start: first + 5, finish: first + 7 });
    assert.deepEqual(move(1.4, SnapUnit.weeks, 1), { start: first, finish: first + 2 });
    assert.deepEqual(move(1.5, SnapUnit.weeks, 1), { start: first + 7, finish: first + 9 });
    assert.deepEqual(move(4, SnapUnit.months, 1), { start: day(2026, 11, 2), finish: day(2026, 11, 4) });
    assert.deepEqual(move(40, SnapUnit.months, 1), { start: day(2026, 12, 1), finish: day(2026, 12, 3) });
    assert.deepEqual(move(70, SnapUnit.months, 3), { start: day(2027, 1, 1), finish: day(2027, 1, 5) });
});

test('a bar moved with a snap starts on the first working day of the step from both sides', () => {
    const calendars = { day: createCalendar({ off: [0, 6], days: [day(2026, 11, 23), 1] }) };
    const move = (start, delta, unit, alt = false) => snapBar(calendars, { start, finish: start + 2 }, 'move', delta, { unit, count: 1, weekStart: 1 }, false, alt).start;
    assert.equal(move(day(2026, 10, 1), 28, SnapUnit.months), day(2026, 11, 2));
    assert.equal(move(day(2026, 12, 1), -28, SnapUnit.months), day(2026, 11, 2));
    assert.equal(move(day(2026, 12, 1), -28, SnapUnit.months, true), day(2026, 11, 1));
    assert.deepEqual([-14, -0.2, 0.2, 14].map(x => move(day(2026, 11, 2), x, SnapUnit.months)), [day(2026, 11, 2), day(2026, 11, 2), day(2026, 11, 2), day(2026, 12, 1)]);
    assert.equal(move(day(2026, 11, 16), 7, SnapUnit.weeks), day(2026, 11, 24));
    assert.equal(move(day(2026, 11, 30), -7, SnapUnit.weeks), day(2026, 11, 24));
    assert.equal(move(day(2026, 11, 1), 3, SnapUnit.months), day(2026, 11, 1));
});

test('a step without a working day is skipped in the direction of the move', () => {
    const closed = [28, 29, 30, 31, 32, 33, 34].map(x => day(2026, 12, x));
    const calendars = { day: createCalendar({ off: [0, 6], days: closed.flatMap(x => [x, 1]) }), time: createTimeCalendar({ off: [0, 6], dayTimes: closed.flatMap(x => [x, 0]) }) };
    const snap = { unit: SnapUnit.weeks, count: 1, weekStart: 1 };
    const move = (start, delta) => snapBar(calendars, { start, finish: start + 2 }, 'move', delta, snap, false, false).start;
    assert.deepEqual([-10, -7, -4, -3].map(x => move(day(2027, 1, 4), x)), [day(2026, 12, 21), day(2026, 12, 21), day(2026, 12, 21), day(2027, 1, 4)]);
    assert.deepEqual([3, 4, 7, 10].map(x => move(day(2026, 12, 21), x)), [day(2026, 12, 21), day(2027, 1, 4), day(2027, 1, 4), day(2027, 1, 4)]);
    const moveTime = (start, days) => snapBar(calendars, { start: at(start, 10), finish: at(start, 15) }, 'move', days * 1440, snap, true, false).start;
    assert.equal(moveTime(day(2027, 1, 4), -7), at(day(2026, 12, 21), 8));
    assert.equal(moveTime(day(2026, 12, 21), 7), at(day(2027, 1, 4), 8));
});

test('the search for the first working day of a step stops after ten years', () => {
    const inner = createCalendar({ off: [0, 1, 2, 3, 4, 5, 6], days: [day(2026, 11, 2), 2] });
    let asked = 0;
    const isWorking = x => {
        asked++;
        return inner.isWorking(x);
    };
    snapBar({ day: { ...inner, isWorking } }, { start: day(2026, 11, 2), finish: day(2026, 11, 2) }, 'move', 400, { unit: SnapUnit.months, count: 12, weekStart: 1 }, false, false);
    assert.ok((asked > 3650) && (asked < 4400), `${asked}`);
});

test('the ends moved with a snap take the days of whole cells and never cross', () => {
    const calendars = { day: createCalendar(null) };
    const task = { start: first + 2, finish: first + 10 };
    const drag = (zone, delta, alt = false) => snapBar(calendars, task, zone, delta, { unit: SnapUnit.weeks, count: 1, weekStart: 1 }, false, alt);
    assert.deepEqual(drag('start', -1), { start: first, finish: first + 10 });
    assert.deepEqual(drag('start', -9), { start: first - 7, finish: first + 10 });
    assert.deepEqual(drag('start', 30), { start: first + 7, finish: first + 10 });
    assert.deepEqual(drag('finish', 1), { start: first + 2, finish: first + 11 });
    assert.deepEqual(drag('finish', 1, true), { start: first + 2, finish: first + 13 });
    assert.deepEqual(drag('finish', 9), { start: first + 2, finish: first + 18 });
    assert.deepEqual(drag('finish', -30), { start: first + 2, finish: first + 4 });
    assert.deepEqual(snapBar(calendars, task, 'start', 30, { unit: SnapUnit.days, count: 1, weekStart: 1 }, false, false), { start: first + 10, finish: first + 10 });
    assert.deepEqual(snapBar(calendars, task, 'finish', -30, { unit: SnapUnit.days, count: 1, weekStart: 1 }, false, false), { start: first + 2, finish: first + 2 });
});

test('a bar moved in hours with a snap lands on working time after the boundary', () => {
    const calendars = { time: createTimeCalendar(null) };
    const task = { start: at(first, 10), finish: at(first, 15) };
    const move = (minutes, unit, count, alt = false) => snapBar(calendars, task, 'move', minutes, { unit, count, weekStart: 1 }, true, alt);
    assert.deepEqual(move(20, SnapUnit.minutes, 30), { start: at(first, 10, 30), finish: at(first, 15, 30) });
    assert.deepEqual(move(14, SnapUnit.minutes, 30), { start: at(first, 10), finish: at(first, 15) });
    assert.deepEqual(move(120, SnapUnit.hours, 4), { start: at(first, 13), finish: at(first, 17) });
    assert.deepEqual(move(120, SnapUnit.hours, 4, true), { start: at(first, 12), finish: at(first, 17) });
    assert.deepEqual(move(1440, SnapUnit.days, 1), { start: at(first + 1, 8), finish: at(first + 1, 12) });
    assert.deepEqual(move(5 * 1440, SnapUnit.days, 1), { start: at(first + 7, 8), finish: at(first + 7, 12) });
    assert.deepEqual(move(-1440, SnapUnit.days, 1), { start: at(first - 3, 8), finish: at(first - 3, 12) });
    assert.deepEqual(move(7 * 1440, SnapUnit.weeks, 1), { start: at(first + 7, 8), finish: at(first + 7, 12) });
});

test('the ends moved in hours with a snap stay on working time and never cross', () => {
    const calendars = { time: createTimeCalendar(null) };
    const task = { start: at(first, 10), finish: at(first, 15) };
    const drag = (zone, minutes, unit, count, alt = false) => snapBar(calendars, task, zone, minutes, { unit, count, weekStart: 1 }, true, alt);
    assert.deepEqual(drag('start', 95, SnapUnit.hours, 1), { start: at(first, 13), finish: task.finish });
    assert.deepEqual(drag('start', 95, SnapUnit.hours, 1, true), { start: at(first, 12), finish: task.finish });
    assert.deepEqual(drag('start', 900, SnapUnit.hours, 1), { start: at(first, 14), finish: task.finish });
    assert.deepEqual(drag('start', 900, SnapUnit.days, 1), { start: at(first, 8), finish: task.finish });
    assert.deepEqual(drag('finish', 200, SnapUnit.hours, 1), { start: task.start, finish: at(first, 17) });
    assert.deepEqual(drag('finish', -900, SnapUnit.minutes, 45), { start: task.start, finish: at(first, 10, 30) });
    assert.deepEqual(drag('finish', 60, SnapUnit.days, 1), { start: task.start, finish: at(first, 17) });
    const lunch = { start: at(first, 11), finish: at(first, 13) };
    assert.deepEqual(snapBar(calendars, lunch, 'start', 60, { unit: SnapUnit.hours, count: 4, weekStart: 1 }, true, false), { start: at(first, 11), finish: at(first, 13) });
});

test('progress in hours counts the working time under the pointer', () => {
    const calendar = createTimeCalendar(null);
    const task = { start: at(first, 8), finish: at(first + 1, 17) };
    assert.equal(timeProgressAt(calendar, task, at(first, 17)), 50);
    assert.equal(timeProgressAt(calendar, task, at(first, 12, 30)), 25);
    assert.equal(timeProgressAt(calendar, task, at(first, 7)), 0);
    assert.equal(timeProgressAt(calendar, task, at(first + 2, 9)), 100);
    assert.equal(timeProgressAt(calendar, { start: at(first, 18), finish: at(first, 20) }, at(first, 19)), 50);
});

test('a dropped task starts and ends where the C# code puts it', () => {
    for (const item of hours.calendars) {
        const pair = { day: createCalendar(item.calendar), time: createTimeCalendar(item.calendar) };
        for (const [hourly, value, amount, unit, alt, start, finish, milestone] of item.drops) {
            assert.deepEqual(dropRange(pair, hourly === 1, value, amount, unit, alt === 1), { start, finish, milestone: milestone === 1 }, `${item.name} ${hourly} ${value} ${amount} ${unit} ${alt}`);
        }
    }
});

test('a drop without a usable duration takes one working day or one working hour', () => {
    assert.deepEqual(dropAmount(null, null, false, 0), { amount: 1, unit: 0 });
    assert.deepEqual(dropAmount(null, 2, true, 2), { amount: 1, unit: 1 });
    assert.deepEqual(dropAmount(-1, 0, false, 1), { amount: 1, unit: 0 });
    assert.deepEqual(dropAmount(Number.NaN, 0, true, 0), { amount: 1, unit: 1 });
    assert.deepEqual(dropAmount(3, null, false, 1), { amount: 3, unit: 1 });
    assert.deepEqual(dropAmount(0, 2, false, 0), { amount: 0, unit: 2 });
});

test('a day off starts and ends on the nominal working day', () => {
    assert.deepEqual(createTimeCalendar({ off: [0, 6], nominal: [540, 1080] }).nominal, [540, 1080]);
    assert.deepEqual(createTimeCalendar({ off: [0, 6] }).nominal, [480, 720, 780, 1020]);
    assert.deepEqual(createTimeCalendar({ off: [0, 1, 2, 3, 4, 5, 6] }).nominal, [0, 1440]);
    const pair = { day: createCalendar({ off: [0, 6] }), time: createTimeCalendar({ off: [0, 6], nominal: [540, 1080] }) };
    assert.deepEqual(dropRange(pair, false, first + 5, 1, 0, true), { start: at(first + 5, 9), finish: at(first + 5, 18), milestone: false });
    assert.deepEqual(dropRange(pair, false, first + 5, 1, 0, false), { start: at(first + 7, 8), finish: at(first + 7, 17), milestone: false });
});

test('an image dropped while it is built is not kept', async () => {
    const view = Object.create(GanttView.prototype);
    view.exports = new Map();
    view.buildExport = async () => ({ blob: new Blob(['image']) });

    const kept = view.exportGantt({ frame: 1 });
    const dropped = view.exportGantt({ frame: 2 });
    view.dropExport(2);
    await Promise.all([kept, dropped]);

    assert.equal(view.takeExport(2).size, 0);
    assert.equal(view.takeExport(1).size, 5);
    assert.equal(view.takeExport(1).size, 0);
    assert.equal(view.exports.size, 0);
});

function scrollView(t) {
    t.mock.timers.enable({ apis: ['setTimeout'] });
    const view = Object.create(GanttView.prototype);
    const place = {
        origin: 1000,
        dayWidth: 20,
        get axis() {
            return createAxis(this.origin, this.dayWidth);
        }
    };
    const calls = [];
    Object.assign(view, {
        root: { dataset: {} },
        scroller: { scrollLeft: 0, scrollTop: 0, clientWidth: 1000 },
        left: 0,
        timeline: true,
        settled: null,
        unsettled: false,
        data: () => place,
        tableWidth: () => 200,
        call: (...args) => calls.push(args)
    });
    const stop = (left, top = 0) => {
        view.scroller.scrollLeft = left;
        view.scroller.scrollTop = top;
        view.settleScroll();
        t.mock.timers.tick(150);
        return calls.pop();
    };
    return { view, place, calls, stop };
}

test('a stop tells the shown days only when the view moved sideways', t => {
    const { place, stop } = scrollView(t);

    assert.deepEqual(stop(0), ['ScrolledAsync', 1000, 0, 0, 40]);
    assert.deepEqual(stop(0, 60), ['ScrolledAsync', 1000, 0, 60, 0]);
    assert.deepEqual(stop(100, 60), ['ScrolledAsync', 1000, 5, 60, 40]);

    place.origin = 635;

    assert.deepEqual(stop(7400, 60), ['ScrolledAsync', 635, 370, 60, 0]);
});

function placedView({ origin = 20400, count = 1000, off = [0, 6], hides = true, layout = 'Both', hidden = false } = {}) {
    const root = { dataset: { scroll: '1 0 0' } };
    let stored = 0;
    let top = 0;
    const snap = value => (page.snaps ? Math.round(value) : value);
    const scroller = {
        get scrollTop() {
            return page.hidden ? 0 : top;
        },
        set scrollTop(value) {
            top = page.hidden ? top : value;
        },
        get clientWidth() {
            return page.hidden ? 0 : 1000;
        },
        get scrollWidth() {
            return page.hidden ? 0 : page.layout === 'Table' ? 1000 : (Number(root.dataset.days) * page.width) + (page.layout === 'Both' ? 200 : 0);
        },
        get scrollLeft() {
            if (page.hidden) {
                return 0;
            }

            stored = Math.max(0, Math.min(stored, this.scrollWidth - this.clientWidth));
            return stored;
        },
        set scrollLeft(value) {
            if (!page.hidden) {
                stored = snap(Math.max(0, Math.min(value, this.scrollWidth - this.clientWidth)));
            }
        }
    };
    const page = { width: 20, origin, count, off, hides, layout, hidden, stamp: 1, place: 1, scrolls: 0, snaps: false };
    const axis = () => createAxis(page.origin, page.width, page.hides ? createTimeCalendar({ off: page.off }) : null);
    const write = () => Object.assign(root.dataset, {
        origin: `${page.origin}`,
        dayWidth: `${page.width}`,
        calendarStamp: `${page.stamp}`,
        place: `${page.place}`,
        days: `${Math.round(axis().x(page.origin + page.count) / page.width)}`,
        hidesOffDays: page.hides ? 'true' : ''
    });
    write();
    const view = Object.assign(Object.create(GanttView.prototype), {
        root,
        scroller,
        calendarStamp: '1',
        timeCalendar: createTimeCalendar({ off }),
        pending: [],
        left: 0,
        early: null,
        waiting: false,
        asked: [],
        parked: null,
        placed: '1',
        timeline: !hidden && (layout !== 'Table'),
        unsettled: false,
        state: {},
        target: '1 0 0',
        part: name => ((name === 'body') && (page.layout !== 'Table') ? {} : null),
        tableWidth: () => (page.layout === 'Both' ? 200 : 0),
        frame: 1,
        settleScroll: () => { page.scrolls++; }
    });
    for (const name of ['measureText', 'settleLive', 'layout', 'ensureLayers', 'settlePending', 'placeReorders', 'refreshExternal', 'placeIndicators', 'refreshActive', 'applySelection', 'setMovable', 'drawOverlay', 'placeSink', 'request']) {
        view[name] = () => {};
    }

    view.axis = view.axisOf(root.dataset);
    const change = values => {
        page.stamp += values.off ? 1 : 0;
        page.place++;
        Object.assign(page, values);
        write();
    };
    const send = () => view.setCalendar({ off: page.off }, page.stamp);
    const scroll = left => {
        scroller.scrollLeft = left;
        view.scrolled();
    };
    return {
        view,
        root,
        page,
        change,
        send,
        scroll,
        settle: () => scroll(scroller.scrollLeft),
        goTo: day => {
            root.dataset.scroll = `${Number(root.dataset.scroll.split(' ')[0]) + 1} ${day} 0`;
        },
        reveal: (day, { row = -1, end = false, ahead = 0 } = {}) => view.reveal({ x: axis => axis.x(day), row, end, stamp: page.place + ahead }),
        x: day => axis().x(day),
        day: () => axis().at(scroller.scrollLeft),
        arrive: order => {
            if (order === 'server') {
                view.rendered();
                view.rendered();
                scroll(scroller.scrollLeft);
                send();
            } else {
                send();
                view.rendered();
            }
        }
    };
}

test('a new calendar keeps the day at the left while the days off are hidden', () => {
    for (const order of ['server', 'wasm']) {
        const { view, page, change, scroll, x, day, arrive } = placedView();
        scroll(x(20500.5));
        view.press = { start: { x: 500 }, scroll: { left: view.scroller.scrollLeft } };
        const before = view.scroller.scrollLeft;
        page.scrolls = 0;

        change({ off: [0] });
        arrive(order);

        const moved = x(20500.5) - before;
        assert.ok(moved > 200);
        assert.equal(day(), 20500.5, order);
        assert.deepEqual([view.press.start.x, view.press.scroll.left], [500 + moved, view.scroller.scrollLeft]);
        assert.ok(page.scrolls > 0);
    }
});

test('a new calendar moves nothing while every day is shown', () => {
    const { view, page, change, scroll, send } = placedView({ hides: false });
    scroll(2010);
    page.scrolls = 0;

    change({ off: [0] });
    view.rendered();
    send();

    assert.equal(view.scroller.scrollLeft, 2010);
    assert.equal(page.scrolls, 0);
});

test('another plan with another calendar is shown at its own place', () => {
    for (const order of ['server', 'wasm']) {
        for (const off of [[0], [0, 6]]) {
            const { change, scroll, goTo, day, arrive } = placedView();
            scroll(5000);

            change({ origin: 20600, off });
            goTo(20965);
            arrive(order);

            assert.equal(day(), 20965, `${order} ${off}`);
        }
    }
});

test('a place given together with a calendar is shown', () => {
    for (const order of ['server', 'wasm']) {
        const { change, scroll, goTo, day, arrive } = placedView();
        scroll(5000);

        change({ off: [0] });
        goTo(20700);
        arrive(order);

        assert.equal(day(), 20700, order);
    }
});

test('hiding and showing the days off far to the right keeps the day at the left', () => {
    const { view, change, scroll, x, settle, day } = placedView({ hides: false });
    scroll(x(21252));

    change({ hides: true });
    view.rendered();
    assert.equal(day(), 21252);
    settle();

    change({ hides: false });
    view.rendered();
    assert.equal(day(), 21252);
});

test('a calendar with more days off far to the right keeps the day at the left', () => {
    for (const order of ['server', 'wasm']) {
        const { change, scroll, x, day, settle, arrive } = placedView({ off: [0] });
        scroll(x(21275));

        change({ off: [0, 1, 6] });
        arrive(order);
        settle();

        assert.equal(day(), 21275, order);

        scroll(x(20505));
        change({ off: [0] });
        arrive(order);

        assert.equal(day(), 20505, order);
    }
});

test('an earlier end of the range together with a later start keeps the day at the left', () => {
    const { view, change, scroll, x, day } = placedView({ hides: false });
    scroll(x(21300));

    change({ origin: 20700, count: 700 });
    view.rendered();

    assert.equal(day(), 21300);
});

test('a shorter range alone stops at its end', () => {
    const { view, change, scroll, x } = placedView({ hides: false });
    scroll(x(21300));

    change({ count: 500 });
    view.rendered();

    assert.equal(view.scroller.scrollLeft, (500 * 20) - 800);
});

test('a place given after a jump wins over the jump that still waits', () => {
    const later = placedView();
    later.change({ off: [0] });
    later.view.rendered();
    later.reveal(20702, { row: 30 });
    later.goTo(20650);
    later.change({ count: 990 });
    later.view.rendered();
    later.send();
    assert.equal(later.day(), 20650);
    assert.equal(later.view.scroller.scrollTop, 0);

    const ahead = placedView();
    ahead.reveal(20702, { ahead: 1 });
    ahead.goTo(20600);
    ahead.change({ off: [0] });
    ahead.view.rendered();
    ahead.goTo(20650);
    ahead.view.rendered();
    ahead.send();
    assert.equal(ahead.day(), 20650);

    const drawn = placedView();
    drawn.change({ off: [0] });
    drawn.view.rendered();
    drawn.reveal(20702);
    drawn.goTo(20650);
    drawn.change({ hides: false });
    drawn.view.rendered();
    assert.equal(drawn.day(), 20650);

    const together = placedView();
    together.reveal(20702, { ahead: 1 });
    together.goTo(20600);
    together.change({ off: [0] });
    together.view.rendered();
    together.view.rendered();
    together.send();
    assert.equal(together.day(), 20700);

    const hidden = placedView({ hidden: true });
    hidden.reveal(20702);
    hidden.goTo(20650);
    hidden.view.rendered();
    hidden.page.hidden = false;
    hidden.view.resized();
    assert.equal(hidden.day(), 20650);
});

test('a scroll, a jump and a further change are kept until the calendar comes', () => {
    const scrolled = placedView();
    scrolled.scroll(scrolled.x(20503));
    scrolled.change({ off: [0] });
    scrolled.view.rendered();
    scrolled.scroll(scrolled.view.scroller.scrollLeft + 40);
    scrolled.send();
    assert.equal(scrolled.day(), 20505);

    const jumped = placedView();
    jumped.scroll(jumped.x(20500));
    jumped.change({ off: [0] });
    jumped.goTo(20600);
    jumped.view.rendered();
    jumped.reveal(20702);
    jumped.send();
    assert.equal(jumped.day(), 20700);
    jumped.scroll(1000);
    jumped.view.rendered();
    assert.equal(jumped.view.scroller.scrollLeft, 1000);
    jumped.scroll(jumped.x(20501));
    jumped.change({ hides: false });
    jumped.view.rendered();
    assert.equal(jumped.day(), 20501);

    const twice = placedView({ off: [0] });
    twice.scroll(twice.x(21275));
    twice.change({ off: [0, 6] });
    twice.view.rendered();
    twice.settle();
    twice.change({ off: [0, 1, 6] });
    twice.view.rendered();
    twice.settle();
    twice.view.setCalendar({ off: [0, 6] }, 2);
    twice.settle();
    twice.send();
    assert.equal(twice.day(), 21275);

    const shown = placedView();
    shown.scroll(shown.x(20500));
    shown.change({ off: [0] });
    shown.view.rendered();
    shown.change({ hides: false });
    shown.view.rendered();
    shown.send();
    assert.equal(shown.day(), 20500);

    const back = placedView({ hides: false });
    back.scroll(back.x(21252));
    back.change({ hides: true, off: [0] });
    back.view.rendered();
    back.settle();
    back.change({ hides: false });
    back.view.rendered();
    assert.equal(back.day(), 21252);
});

test('the place before the scroll event is kept', () => {
    for (const left of [6000, 13200]) {
        const { view, change, scroll, day } = placedView({ hides: false });
        scroll(10000);
        view.scroller.scrollLeft = left;

        change({ origin: 20600, count: 700 });
        view.rendered();

        assert.equal(day(), 20400 + (left / 20));
    }

    const { view, change, scroll, x, day } = placedView({ hides: false });
    scroll(x(21303));
    change({ hides: true });
    view.rendered();
    change({ origin: 20680, count: 720 });
    view.rendered();
    assert.equal(day(), 21303);
});

test('a zoom that ends before the calendar comes keeps its day', () => {
    const { view, change, scroll, x, day, send } = placedView();
    view.zoom = { sent: true, width: 40, anchor: x(20500) / 20, axis: view.axis, offset: 0 };
    view.endZoom = () => { view.zoom = null; };
    scroll(x(21303));

    change({ off: [0, 1, 6] });
    view.rendered();
    change({ width: 40 });
    view.rendered();
    send();

    assert.equal(day(), 20500);
});

test('a render while a commit waits for its answer moves nothing and keeps the wait', () => {
    for (const hides of [true, false]) {
        const { view, change, scroll, x, day, send } = placedView({ hides });
        let settled = 0;
        view.settlePending = () => { settled++; };
        view.waiting = true;
        scroll(x(20500));

        view.rendered();
        assert.deepEqual([day(), view.waiting, settled], [20500, true, 1]);

        change({ off: [0] });
        view.rendered();
        send();
        assert.deepEqual([day(), view.waiting], [20500, true]);

        view.waiting = false;
        view.rendered();
        assert.deepEqual([day(), view.waiting], [20500, false]);
    }
});

test('a new day width keeps the day at the left', () => {
    for (const hides of [true, false]) {
        const { view, change, scroll, x, day } = placedView({ hides });
        scroll(x(20500));

        change({ width: 7 });
        view.rendered();
        assert.equal(day(), 20500);

        change({ width: 31 });
        view.rendered();
        assert.equal(day(), 20500);
    }

    const far = placedView({ hides: false });
    far.scroll(far.x(21300));
    far.change({ width: 3 });
    far.view.rendered();
    far.change({ width: 20 });
    far.view.rendered();
    assert.equal(far.day(), 21133 + (1 / 3));
});

test('a zoom of the user moves the view only once', () => {
    const { view, change, scroll, x, day } = placedView({ hides: false });
    const offset = 300;
    scroll(x(20500));
    view.zoom = { sent: true, width: 40, anchor: (x(20500) + offset) / 20, axis: view.axis, offset };
    view.endZoom = () => { view.zoom = null; };

    change({ width: 40 });
    view.rendered();
    assert.equal(day(), 20507.5);

    change({});
    view.rendered();
    assert.equal(day(), 20507.5);
});

test('a place asked while a zoom waits for its answer wins over the place of the zoom', () => {
    for (const jump of [false, true]) {
        const { view, change, scroll, x, day, goTo, reveal } = placedView();
        view.scroller.classList = { add() {}, remove() {} };
        view.endZoom = () => { view.zoom = null; };
        scroll(x(20500));
        Object.assign(view.beginZoom(300), { sent: true, width: 40 });
        change({ origin: 20350, count: 1050 });
        view.rendered();
        if (jump) {
            reveal(20702);
        } else {
            goTo(20700);
            view.rendered();
        }

        assert.equal(day(), 20700);
        change({ width: 40 });
        view.rendered();
        assert.equal(day(), 20700);
    }
});

test('a zoom keeps its day when the days on the axis change on the way', () => {
    const steps = [
        ({ change, send }) => { change({ off: [0] }); send(); },
        ({ view, change, send }) => { view.rendered(); change({ off: [0] }); view.rendered(); send(); },
        ({ change }) => change({ hides: false }),
        ({ change }) => change({ origin: 20350, count: 1050 })
    ];
    for (const step of steps) {
        for (const first of ['zoom', 'step']) {
            const placed = placedView();
            const { view, scroll, x, day, change, send } = placed;
            view.scroller.classList = { add() {}, remove() {} };
            view.endZoom = () => { view.zoom = null; };
            scroll(x(21303));
            if (first === 'step') {
                change({ off: [0, 1, 6], width: 21, origin: 20360, count: 1040 });
                view.rendered();
            }

            Object.assign(view.beginZoom(0), { sent: true, width: 40 });
            step(placed);
            view.rendered();
            change({ width: 40 });
            view.rendered();
            send();
            assert.equal(day(), 21303, `${first} ${step}`);
        }
    }
});

function zoomedView(options) {
    const placed = placedView(options);
    const { view, page, root, change, scroll } = placed;
    page.snaps = true;
    page.limit = options.limit ?? 64;
    const told = [];
    const zoomed = [];
    Object.assign(root, { querySelectorAll: () => [] });
    Object.assign(root.dataset, { projectStart: '20500', projectFinish: '20560' });
    Object.assign(view.scroller, { classList: { add() {}, remove() {}, toggle() {} }, style: { setProperty() {}, removeProperty() {} } });
    Object.assign(view.state, { minDayWidth: options.low ?? 0.5, maxDayWidth: page.limit, defaultDayWidth: 24 });
    Object.assign(view, {
        zoom: null,
        settled: null,
        textSize: 12,
        options: { bandLimits: limits },
        call: (method, ...args) => {
            if (method === 'ScrolledAsync') {
                told.push(args);
            } else if (method === 'ZoomAsync') {
                zoomed.push(args[1]);
                change({ width: args[1] });
                view.rendered();
                return { then: () => {} };
            }

            return Promise.resolve();
        }
    });
    delete view.settleScroll;
    const press = name => {
        const before = view.scroller.scrollLeft;
        view.zoomCommand(name);
        if (view.scroller.scrollLeft !== before) {
            view.scrolled();
        }

        options.t.mock.timers.tick(200);
        return told.splice(0);
    };
    return { ...placed, told, zoomed, press, start: day => {
        scroll(placed.x(day));
        options.t.mock.timers.tick(200);
        const [origin, left] = told.splice(0).pop();
        return origin + left;
    } };
}

test('the zoom commands keep the time at the left however often they are used', t => {
    t.mock.timers.enable({ apis: ['setTimeout'] });
    for (const [hides, hourly, place] of [[false, false, 20773], [true, false, 20773], [false, true, 20773 + (1 / 3)], [true, true, 20773 + (1 / 3)]]) {
        const { view, page, zoomed, press, start, x } = zoomedView({ t, hides, limit: hourly ? 3456 : 64, count: 1500 });
        view.state.hourly = hourly;
        const day = start(place);
        const names = [...Array(4).fill('ZoomIn'), ...Array(9).fill('ZoomOut'), 'ResetZoom', 'ZoomIn', 'ZoomOut', 'ResetZoom'];
        for (const name of names) {
            for (const [origin, left] of press(name)) {
                assert.ok(Math.abs(origin + left - day) < 1e-9, `${name} ${page.width} ${origin + left}`);
            }

            assert.ok(Math.abs(view.scroller.scrollLeft - x(day)) < 0.51, `${name} ${page.width} ${view.scroller.scrollLeft} ${x(day)}`);
        }

        assert.equal(page.width, 24);
        assert.ok(zoomed.length > 10);
    }
});

test('a zoom command at a limit of the width moves nothing and tells nothing', t => {
    t.mock.timers.enable({ apis: ['setTimeout'] });
    for (const [name, limit] of [['ZoomIn', { limit: 20 }], ['ZoomOut', { low: 20 }]]) {
        const { view, zoomed, press, start, x } = zoomedView({ t, hides: false, ...limit });
        start(20600.25);

        assert.deepEqual(press(name), []);
        assert.deepEqual(zoomed, []);
        assert.equal(view.scroller.scrollLeft, x(20600.25));
        assert.equal(view.zoom, null);
    }
});

test('the zoom commands stay at the ends of the range', t => {
    t.mock.timers.enable({ apis: ['setTimeout'] });
    const { view, press, start, x } = zoomedView({ t, hides: false });
    start(20400);
    press('ZoomIn');
    press('ZoomOut');
    assert.equal(view.scroller.scrollLeft, 0);

    start(21400);
    const day = 20400 + (view.scroller.scrollLeft / 20);
    press('ZoomIn');
    assert.ok(Math.abs(view.scroller.scrollLeft - x(day)) <= 0.5);
    press('ResetZoom');
    assert.ok(Math.abs(view.scroller.scrollLeft - x(day)) <= 0.5);
    press('ZoomOut');
    assert.equal(view.scroller.scrollLeft, Math.round(view.scroller.scrollWidth - 1000));
});

test('zooming out tells the shown days though the day at the left stays', t => {
    t.mock.timers.enable({ apis: ['setTimeout'] });
    const { press, start } = zoomedView({ t, hides: false });
    start(20500);
    assert.deepEqual(press('ZoomOut').map(x => Math.round(x[3])), [50]);
    assert.deepEqual(press('ResetZoom').map(x => Math.round(x[3])), [33]);

    start(20400);
    assert.deepEqual(press('ZoomOut').map(x => Math.round(x[3])), [42]);
});

test('fitting the plan and zooming around the pointer keep their places', t => {
    t.mock.timers.enable({ apis: ['setTimeout'] });
    const { view, page, press, start } = zoomedView({ t, hides: false });
    start(20450);
    press('ZoomToFit');
    assert.equal(Math.round(page.width * 1000), Math.round(800000 / 63));
    assert.ok(Math.abs(view.scroller.scrollLeft - (99 * page.width)) <= 0.5);
    view.scroller.scrollLeft = 0;
    view.scrolled();
    assert.deepEqual(press('ZoomToFit').map(([origin, left]) => origin + left), [20499]);

    const waiting = zoomedView({ t });
    waiting.change({ off: [0], origin: 20300, count: 1100 });
    waiting.view.rendered();
    waiting.press('ZoomToFit');
    waiting.send();
    assert.ok(Math.abs(waiting.day() - 20499) < 0.1);

    start(20450);
    const under = (view.scroller.scrollLeft + 300) / page.width;
    view.beginZoom(300);
    view.scaleZoom(page.width * 1.7);
    view.settleZoom();
    assert.ok(Math.abs(((view.scroller.scrollLeft + 300) / page.width) - under) < 0.05);
});

test('a place that the range does not reach gives way to the place shown', t => {
    t.mock.timers.enable({ apis: ['setTimeout'] });
    const open = () => {
        const sample = zoomedView({ t, hides: false, count: 120 });
        sample.change({ width: 5 });
        sample.goTo(20440);
        sample.view.rendered();
        t.mock.timers.tick(200);
        assert.equal(sample.told.splice(0).pop()[1], 0);
        return sample;
    };

    const keys = open();
    for (const name of ['ZoomIn', 'ZoomIn', 'ZoomIn', 'ZoomIn', 'ResetZoom']) {
        keys.press(name);
        assert.equal(keys.day(), 20400, name);
    }

    const wheel = open();
    for (const width of [6, 10, 24]) {
        wheel.view.beginZoom(300);
        wheel.view.scaleZoom(width);
        wheel.view.settleZoom();
        wheel.view.scrolled();
        if (width > 8) {
            assert.ok(Math.abs(((wheel.view.scroller.scrollLeft + 300) / width) - 50) < 0.1, `${width} ${wheel.view.scroller.scrollLeft}`);
        }
    }

    const wider = open();
    wider.change({ width: 24 });
    wider.view.rendered();
    assert.equal(wider.day(), 20400);

    const table = open();
    table.change({ layout: 'Table' });
    table.view.rendered();
    table.settle();
    t.mock.timers.tick(200);
    assert.equal(table.told.splice(0).pop()[1], 0);
    table.change({ width: 24 });
    table.view.rendered();
    table.change({ layout: 'Both' });
    table.view.rendered();
    assert.equal(table.day(), 20400);

    const fit = zoomedView({ t, hides: false, count: 120, limit: 5 });
    fit.change({ width: 5 });
    fit.view.rendered();
    fit.press('ZoomToFit');
    fit.change({ width: 24 });
    fit.view.rendered();
    assert.equal(fit.day(), 20400);

    const last = zoomedView({ t, off: [0], limit: 20 });
    const day = last.start(21390);
    last.change({ off: [0, 6] });
    last.view.rendered();
    last.press('ZoomIn');
    last.change({ count: 1100 });
    last.view.rendered();
    last.send();
    assert.ok(Math.abs(last.day() - day) < 0.1, `${last.day()} ${day}`);
});

const fitted = days => Math.round(800000 / (days + 2));

test('fitting a plan waits for its rendering, its calendar and the view', t => {
    t.mock.timers.enable({ apis: ['setTimeout'] });
    const { view, page, root, change, zoomed, start, x } = zoomedView({ t, hides: false });
    start(20450);
    view.zoomToFit({ start: 20900, finish: 21000, stamp: page.place + 1 });
    view.rendered();
    assert.deepEqual(zoomed, []);

    change({ origin: 20700 });
    view.rendered();
    assert.equal(Math.round(page.width * 1000), fitted(100));
    assert.ok(Math.abs(view.scroller.scrollLeft - x(20899)) <= 0.5);
    assert.equal(zoomed.length, 1);

    const days = zoomedView({ t });
    days.start(20450);
    days.view.zoomToFit({ start: 20499, finish: 20520, stamp: days.page.place + 1 });
    days.change({ off: [0] });
    days.view.rendered();
    assert.deepEqual(days.zoomed, []);
    days.send();
    assert.equal(Math.round(days.page.width * 1000), fitted(18));
    assert.ok(Math.abs(days.view.scroller.scrollLeft - (days.x(20499) - days.page.width)) <= 0.5);

    const hours = zoomedView({ t, hides: false, limit: 3456 });
    hours.view.state.hourly = true;
    hours.start(20450);
    hours.view.zoomToFit({ start: 20500.5, finish: 20501.5, stamp: hours.page.place });
    assert.equal(Math.round(hours.page.width * 1000), Math.round(800000 / 1.1));
    assert.ok(Math.abs(hours.view.scroller.scrollLeft - hours.x(20500.45)) <= 0.5);
    Object.assign(hours.root.dataset, { projectStart: `${20510 * 1440}`, projectFinish: `${20511.5 * 1440}` });
    hours.view.zoomCommand('ZoomToFit');
    assert.equal(Math.round(hours.page.width * 1000), Math.round(800000 / 1.65));
    assert.ok(Math.abs(hours.view.scroller.scrollLeft - hours.x(20509.925)) <= 0.5);

    for (const next of ['hidden', 'table']) {
        const later = zoomedView({ t, hides: false });
        later.start(20450);
        later.change(next === 'hidden' ? { hidden: true } : { layout: 'Table' });
        later.view.rendered();
        later.view.zoomToFit({ start: 20500, finish: 20561, stamp: later.page.place });
        assert.deepEqual(later.zoomed, [], next);
        later.change({ hidden: false, layout: 'Both' });
        later.view.resized();
        assert.equal(Math.round(later.page.width * 1000), next === 'hidden' ? fitted(61) : 20000);
        assert.ok(Math.abs(later.day() - (next === 'hidden' ? 20499 : 20450)) < 0.1);
    }

    root.dataset.projectStart = '20910';
    root.dataset.projectFinish = '20919';
    view.zoomCommand('ZoomToFit');
    assert.equal(page.width, 64);
    assert.ok(Math.abs(view.scroller.scrollLeft - x(20909)) <= 0.5);
});

test('a waiting fit gives way to what comes after it', t => {
    t.mock.timers.enable({ apis: ['setTimeout'] });
    const open = () => {
        const sample = zoomedView({ t, hides: false });
        sample.start(20450);
        sample.view.zoomToFit({ start: 20900, finish: 21000, stamp: sample.page.place + 2 });
        return sample;
    };
    const draw = ({ view, page, change }) => {
        while (page.place < 3) {
            change({});
        }

        view.rendered();
        view.scrolled();
    };

    const task = open();
    task.reveal(20700, { ahead: 2 });
    draw(task);
    assert.equal(Math.round(task.page.width * 1000), fitted(100));
    assert.ok(Math.abs(task.day() - 20698) < 0.1);

    const end = open();
    end.reveal(20900, { end: true, ahead: 2 });
    end.view.call = (method, ...args) => {
        end.zoomed.push(args[1]);
        return new Promise(() => {});
    };
    draw(end);
    end.change({ width: end.zoomed[0] });
    end.view.rendered();
    assert.ok(Math.abs(end.day() + (800 / end.page.width) - 20902) < 0.1);

    const again = zoomedView({ t, hides: false });
    again.reveal(20700, { ahead: 2 });
    again.view.zoomToFit({ start: 20500, finish: 20510, stamp: 3 });
    again.view.zoomToFit({ start: 20900, finish: 21000, stamp: 3 });
    draw(again);
    assert.equal(again.zoomed.length, 1);
    assert.equal(Math.round(again.page.width * 1000), fitted(100));
    assert.ok(Math.abs(again.day() - 20899) < 0.1);

    const moved = open();
    moved.change({});
    moved.change({});
    moved.change({ hidden: true });
    moved.view.rendered();
    moved.goTo(20600);
    moved.view.rendered();
    moved.change({ hidden: false });
    moved.view.rendered();
    assert.equal(Math.round(moved.page.width * 1000), fitted(100));
    assert.ok(Math.abs(moved.day() - 20600) < 0.1);

    for (const zoom of [view => view.zoomCommand('ZoomIn'), view => { view.beginZoom(300); view.scaleZoom(25); view.settleZoom(); }]) {
        const other = open();
        zoom(other.view);
        draw(other);
        assert.equal(other.page.width, 25);
        assert.ok(other.day() < 20500);
    }
});

test('fitting during a zoom waits for the zoom', t => {
    t.mock.timers.enable({ apis: ['setTimeout'] });
    for (const width of [30, 20]) {
        const { view, page, zoomed, start } = zoomedView({ t, hides: false });
        start(20450);
        view.beginZoom(300);
        view.scaleZoom(width);
        view.zoomCommand('ZoomToFit');
        assert.deepEqual(zoomed, []);

        view.settleZoom();
        assert.equal(zoomed.length, width === 30 ? 2 : 1);
        assert.equal(Math.round(page.width * 1000), fitted(61));
    }
});

test('a place between two pixels is told as it was given', t => {
    t.mock.timers.enable({ apis: ['setTimeout'] });
    const { view, page, change, scroll, goTo, told, x } = zoomedView({ t, hides: false });
    goTo(20399.99);
    view.rendered();
    view.scrolled();
    t.mock.timers.tick(200);
    assert.deepEqual(told.pop().slice(0, 2), [20400, 0]);
    change({ width: 15.36 });
    view.rendered();
    for (const day of [20770, 20771, 20772, 20773]) {
        goTo(day);
        view.rendered();
        view.scrolled();
        t.mock.timers.tick(200);
        const [origin, left] = told.pop();
        assert.equal(origin + left, day);
        change({ width: 15.36 + day - 20769 });
        view.rendered();
        view.scrolled();
        t.mock.timers.tick(200);
        assert.equal(told.pop()[1], day - 20400);
        change({ width: 15.36 });
        view.rendered();
    }

    scroll(x(20773) + 1);
    scroll(view.scroller.scrollLeft + 1);
    t.mock.timers.tick(200);
    assert.ok(told.pop()[1] > 373.06);

    page.snaps = false;
    scroll(1000);
    globalThis.devicePixelRatio = 2;
    try {
        scroll(1000.5);
    } finally {
        delete globalThis.devicePixelRatio;
    }

    assert.equal(view.left, 1000.5);
});

test('a day width that the view does not take for its zoom keeps the day at the left until the answer comes', () => {
    const { view, change, scroll, x, day } = placedView({ hides: false });
    scroll(x(20500));
    view.zoom = { sent: true, width: 40, anchor: (x(20500) + 300) / 20, axis: view.axis, offset: 300 };
    view.endZoom = () => { view.zoom = null; };

    change({ width: 30 });
    view.rendered();
    assert.equal(day(), 20500);

    view.zoom.width = 30;
    view.rendered();
    assert.equal(day(), 20505);
});

test('the day at the left comes back with the timeline', () => {
    for (const hides of [true, false]) {
        const { view, change, scroll, x, settle, day } = placedView({ hides });
        scroll(x(20701.5));

        change({ layout: 'Table' });
        view.rendered();
        settle();
        assert.equal(view.scroller.scrollLeft, 0);

        change({ layout: 'Both' });
        view.rendered();
        settle();
        assert.equal(day(), 20701.5);

        change({ layout: 'Timeline' });
        view.rendered();
        settle();
        assert.equal(day(), 20701.5);

        change({ layout: 'Table' });
        view.rendered();
        settle();
        change({ layout: 'Timeline' });
        view.rendered();
        assert.equal(day(), 20701.5);
    }
});

test('changes without the timeline are followed when it comes back', () => {
    for (const order of ['server', 'wasm']) {
        const { view, change, scroll, x, settle, day, send, arrive } = placedView();
        scroll(x(20700));
        change({ layout: 'Table' });
        view.rendered();
        settle();

        change({ off: [0] });
        arrive(order);
        settle();
        change({ origin: 20650, count: 700, width: 33 });
        view.rendered();
        settle();
        change({ layout: 'Both', off: [0, 1] });
        arrive(order);
        settle();
        assert.equal(day(), 20700, order);

        change({ off: [0] });
        view.rendered();
        settle();
        change({ layout: 'Table' });
        view.rendered();
        settle();
        send();
        settle();
        change({ layout: 'Both' });
        view.rendered();
        assert.equal(day(), 20700, order);
    }
});

test('a place given without the timeline is shown when it comes', () => {
    const first = placedView({ layout: 'Table' });
    first.view.target = null;
    first.goTo(20500);
    first.view.rendered();
    first.settle();
    first.change({ layout: 'Both' });
    first.view.rendered();
    assert.equal(first.day(), 20500);

    const later = placedView();
    later.scroll(later.x(20500));
    later.change({ layout: 'Table' });
    later.view.rendered();
    later.settle();
    later.goTo(20601);
    later.root.dataset.scroll = later.root.dataset.scroll.replace(/ 0$/, ' 56');
    later.view.rendered();
    assert.equal(later.view.scroller.scrollTop, 56);
    later.settle();
    later.change({ layout: 'Both' });
    later.view.rendered();
    assert.equal(later.day(), 20601);
});

test('a task shown without the timeline scrolls to its row at once and to its day later', () => {
    for (const end of [false, true]) {
        const { view, root, change, scroll, x, settle, day, reveal } = placedView({ hides: false });
        Object.assign(root.dataset, { rows: '100', rowHeight: '20' });
        view.scroller.clientHeight = 240;
        scroll(x(20500));
        change({ layout: 'Table' });
        view.rendered();
        settle();

        reveal(20700, { row: 50, end });
        assert.equal(view.scroller.scrollTop, 820);
        view.scroller.scrollTop = 0;
        settle();
        view.rendered();
        change({ layout: 'Both' });
        view.rendered();
        assert.equal(day(), end ? 20662 : 20698);
        assert.equal(view.scroller.scrollTop, 0);

        scroll(x(20500));
        view.rendered();
        assert.equal(day(), 20500);

        change({ layout: 'Table' });
        view.rendered();
        settle();
        reveal(20700, { end });
        root.dataset.scroll = '9 20600 0';
        view.rendered();
        change({ layout: 'Both' });
        view.rendered();
        assert.equal(day(), 20600);
    }
});

test('a day shown without the timeline waits for the calendar and gives way to a later one', () => {
    const { view, change, day, send, reveal, settle } = placedView({ layout: 'Table' });
    reveal(20699);
    change({ layout: 'Both', off: [0] });
    view.rendered();
    settle();
    assert.equal(view.asked.length, 0);
    send();
    assert.equal(day(), 20696);

    change({ layout: 'Table' });
    view.rendered();
    settle();
    reveal(20802);
    change({ layout: 'Both', off: [0, 6] });
    view.rendered();
    reveal(20702);
    send();
    assert.equal(day(), 20700);
    view.rendered();
    assert.equal(day(), 20700);
});

test('the timeline that comes back before its calendar is near the day of before', () => {
    const { view, change, scroll, x, settle, day, send } = placedView();
    scroll(x(20700));
    const { left } = view;
    change({ layout: 'Table' });
    view.rendered();
    settle();
    change({ off: [0] });
    view.rendered();
    assert.equal(view.left, left);

    change({ layout: 'Both' });
    view.rendered();
    assert.equal(view.scroller.scrollLeft, left);
    send();
    assert.equal(day(), 20700);
});

test('a view that is hidden keeps its place and takes the last one given', () => {
    const { view, page, change, scroll, x, day, reveal, goTo } = placedView({ hides: false });
    const show = () => {
        page.hidden = false;
        view.resized();
    };
    const hide = () => {
        page.hidden = true;
        view.resized();
    };
    scroll(x(20500));

    hide();
    change({ origin: 20300, width: 30 });
    view.rendered();
    show();
    assert.equal(day(), 20500);

    hide();
    reveal(20702);
    show();
    assert.equal(day(), 20700);

    hide();
    goTo(20600);
    view.rendered();
    show();
    assert.equal(day(), 20600);

    change({ layout: 'Table' });
    view.rendered();
    hide();
    reveal(20802);
    show();
    change({ layout: 'Both' });
    view.rendered();
    assert.equal(day(), 20800);

    const inTable = placedView({ layout: 'Table' });
    Object.assign(inTable.root.dataset, { rows: '100', rowHeight: '20' });
    inTable.view.scroller.clientHeight = 240;
    inTable.page.hidden = true;
    inTable.reveal(20802, { row: 50 });
    assert.equal(inTable.view.scroller.scrollTop, 0);
    inTable.page.hidden = false;
    inTable.view.resized();
    assert.equal(inTable.view.scroller.scrollTop, 820);

    inTable.page.hidden = true;
    inTable.view.resized();
    inTable.root.dataset.scroll = '9 20600 60';
    inTable.view.rendered();
    inTable.page.hidden = false;
    inTable.view.resized();
    assert.equal(inTable.view.scroller.scrollTop, 60);
});

test('a stop without the timeline tells the day that comes back and the rows', t => {
    t.mock.timers.enable({ apis: ['setTimeout'] });
    const { view, page, change, scroll, x } = placedView();
    const calls = [];
    delete view.settleScroll;
    view.settled = null;
    view.call = (...args) => calls.push(args);
    const stop = () => {
        view.scrolled();
        t.mock.timers.tick(150);
        return calls.splice(0);
    };
    scroll(x(20500));
    assert.deepEqual(stop(), [['ScrolledAsync', 20400, 100, 0, 56]]);

    change({ layout: 'Table', width: 30 });
    view.rendered();
    view.scroller.scrollTop = 60;
    assert.deepEqual(stop(), [['ScrolledAsync', 20400, 100, 60, 0]]);

    page.hidden = true;
    view.resized();
    assert.deepEqual(stop(), []);

    page.hidden = false;
    view.resized();
    t.mock.timers.tick(150);
    assert.deepEqual(calls.splice(0), [['ScrolledAsync', 20400, 100, 60, 0]]);

    change({ layout: 'Both', width: 20 });
    view.rendered();
    t.mock.timers.tick(150);
    assert.deepEqual(calls.splice(0), [['ScrolledAsync', 20400, 100, 60, 0]]);

    change({ layout: 'Table' });
    view.rendered();
    view.scrolled();
    change({ origin: 20600, count: 800 });
    view.rendered();
    change({ layout: 'Both' });
    view.rendered();
    t.mock.timers.tick(150);
    assert.deepEqual(calls.splice(0).map(x => x.slice(1, 3)), [[20600, 1]]);
});

test('the drawn days stay near the day that comes back while the timeline is not shown', () => {
    const { view, change, scroll, x, settle } = placedView({ hides: false });
    Object.assign(view.root.dataset, { rows: '100', rowHeight: '20' });
    view.scroller.clientHeight = 240;
    scroll(x(20700));
    const before = view.visible().dayFirst;

    change({ layout: 'Table' });
    view.rendered();
    settle();

    assert.equal(before, 300);
    assert.equal(view.visible().dayFirst, 300);
});

test('a jump waits for the render of its axis', () => {
    for (const order of ['server', 'wasm']) {
        for (const off of [undefined, [0]]) {
            const { view, change, scroll, x, day, arrive, reveal } = placedView();
            scroll(x(20500));

            reveal(21702, { ahead: 1 });
            assert.equal(day(), 20500);
            change({ origin: 21300, ...(off ? { off } : {}) });
            if (off) {
                arrive(order);
            } else {
                view.rendered();
            }

            assert.equal(day(), 21700, order);
            scroll(x(21500));
            view.rendered();
            assert.equal(day(), 21500);
        }
    }
});

test('a jump asked before the drawn axis is taken over waits for it', () => {
    const { view, change, scroll, x, day, reveal } = placedView({ hides: false });
    scroll(x(20500));

    change({ origin: 20700 });
    reveal(21302);
    view.rendered();

    assert.equal(day(), 21300);
});

test('a jump asked after a new place wins over it', () => {
    for (const fits of [false, true]) {
        const { view, x, day, goTo } = placedView({ hides: false });
        goTo(20600);

        view.ask({ fits, stamp: 1, run: () => { view.scroller.scrollLeft = x(21300); } });
        view.rendered();

        assert.equal(day(), 21300, `${fits}`);
    }
});

test('a jump runs on the axis at hand when the one it was asked for has passed', () => {
    const { view, change, scroll, x, day, reveal } = placedView({ hides: false });
    scroll(x(20500));

    reveal(21302, { ahead: 1 });
    change({ origin: 20700 });
    change({ origin: 20800 });
    change({ origin: 20900 });
    view.rendered();
    assert.equal(day(), 21300);

    view.reveal({ x: axis => axis.x(21402), row: -1, end: false, stamp: 1 });
    assert.equal(day(), 21400);
});

test('the last of two jumps wins', () => {
    const { view, change, scroll, x, day, reveal } = placedView({ hides: false });
    scroll(x(20500));

    reveal(21302, { ahead: 1 });
    view.reveal({ x: () => x(20602), row: -1, end: false, stamp: 0 });
    assert.equal(day(), 20600);
    change({ origin: 20300 });
    view.rendered();

    assert.equal(day(), 20600);
});

test('a place and a jump follow the axis that changes again while the calendar is awaited', () => {
    for (const jumps of [false, true]) {
        const { view, change, scroll, x, day, send, reveal, goTo } = placedView();
        scroll(x(20500));

        change({ off: [0] });
        if (jumps) {
            reveal(20702);
        } else {
            goTo(20700);
        }

        view.rendered();
        change({ origin: 20600, off: [0, 1] });
        view.rendered();
        view.setCalendar({ off: [0] }, 2);
        send();

        assert.equal(day(), 20700);
    }
});

test('a stop is told once the calendar of the shown days came', t => {
    t.mock.timers.enable({ apis: ['setTimeout'] });
    const { view, change, scroll, x, send } = placedView();
    const calls = [];
    delete view.settleScroll;
    view.settled = null;
    view.call = (...args) => calls.push(args);
    scroll(x(20500));
    t.mock.timers.tick(150);
    assert.equal(calls.pop()[2], 100);

    change({ off: [0] });
    view.rendered();
    scroll(view.scroller.scrollLeft);
    t.mock.timers.tick(150);
    assert.deepEqual(calls, []);

    send();
    t.mock.timers.tick(150);
    assert.deepEqual(calls.map(x => x[2]), [100]);
});

for (const name of ['drag', 'linking', 'external', 'zoom']) {
    test(`a stop during the ${name} waits for its end`, t => {
        const { view, calls, stop } = scrollView(t);
        view[name] = {};

        assert.deepEqual(stop(100), ['ScrolledAsync', 1000, 5, 0, 0]);

        view[name] = null;
        view.settleAgain();
        t.mock.timers.tick(150);
        assert.deepEqual(calls, [['ScrolledAsync', 1000, 5, 0, 40]]);

        view.settleAgain();
        t.mock.timers.tick(150);
        assert.equal(calls.length, 1);
    });
}

test('the end of a drag, a connection, a drop and a zoom looks at the edges again', t => {
    globalThis.cancelAnimationFrame = () => {};
    t.after(() => delete globalThis.cancelAnimationFrame);
    const list = { remove() {}, removeProperty() {} };
    let count = 0;
    const view = Object.assign(Object.create(GanttView.prototype), {
        root: { classList: list, querySelectorAll: () => [] },
        scroller: { classList: list, style: list },
        drawOverlay() {},
        settleAgain: () => { count++; }
    });

    view.drag = { kind: 'bar' };
    view.finishDrag();
    assert.equal(count, 1);

    view.linking = {};
    view.cancelLinking();
    assert.equal(count, 2);

    view.finishExternal({ ask: {} });
    assert.equal(count, 3);

    view.zoom = {};
    view.endZoom();
    assert.equal(count, 4);
});

test('a view takes a person without the timeline and a task only with it', () => {
    const accepts = (kind, state, parts = ['body']) => Object.assign(Object.create(GanttView.prototype), {
        state: { drops: true, assigns: true, ...state },
        part: name => (parts.includes(name) ? {} : null)
    }).accepts({ kind });

    assert.deepEqual([accepts('assign', {}), accepts('drop', {})], [true, true]);
    assert.deepEqual([accepts('assign', { drops: false }, []), accepts('drop', {}, [])], [true, false]);
    assert.deepEqual([accepts('assign', { assigns: false }), accepts('drop', { drops: false })], [false, false]);
    assert.deepEqual([accepts('assign', { readOnly: true }), accepts('drop', { readOnly: true })], [false, false]);
});

function assignView({ rows, bars = [], byResource = false, table = true, body = true, total = false, adds = false }) {
    const rect = (left, top, right, bottom) => ({ getBoundingClientRect: () => ({ left, top, right, bottom, width: right - left, height: bottom - top }) });
    return Object.assign(Object.create(GanttView.prototype), {
        state: { byResource, total, adds },
        scroller: { ...rect(0, 0, 500, 200), clientWidth: 500, clientHeight: 200 },
        tableWidth: () => (table ? 100 : 0),
        part: name => (name === 'table' && table ? rect(0, 40, 100, 240) : name === 'body' && body ? rect(table ? 100 : 0, 40, 500, 240) : null),
        data: () => ({ rowHeight: 20, rows: rows.length, tops: null, rowStamp: 7 }),
        rowAt: y => Math.floor(y / 20),
        tableRow: row => (table ? { dataset: rows[row] === null ? {} : { id: rows[row] } } : null),
        barsAt: row => bars.filter(x => x.row === row).map(x => ({ dataset: { id: x.id }, ...x })),
        taskOf: bar => bar,
        geometry: ({ left, right }) => ({ left, right })
    });
}

test('a person goes to the task of the row wherever the pointer is on it', () => {
    const view = assignView({ rows: [null, 'a', 'b', null], total: true, adds: true });
    const at = (x, y) => view.assignTarget({ x, y });

    assert.deepEqual(at(10, 65), { id: 'a', row: 1, stamp: 7, whole: true, key: 'a' });
    assert.deepEqual(at(400, 85), { id: 'b', row: 2, stamp: 7, whole: true, key: 'b' });
    assert.deepEqual([at(10, 45), at(10, 105), at(10, 125), at(10, 30), at(-1, 65), at(500, 65), at(10, 200)], [null, null, null, null, null, null, null]);
});

test('on the resource view the row of a person takes a person only on a bar', () => {
    const view = assignView({ rows: [null, 'a'], bars: [{ id: 'a', row: 0, left: 50, right: 90 }], byResource: true });
    const at = (x, y) => view.assignTarget({ x, y });

    assert.deepEqual(at(170, 45), { id: 'a', row: 0, stamp: 7, whole: false, key: 'a' });
    assert.deepEqual([at(148, 45)?.id, at(192, 45)?.id], ['a', 'a']);
    assert.deepEqual([at(147, 45), at(193, 45), at(60, 45)], [null, null, null]);
    assert.deepEqual(at(300, 65), { id: 'a', row: 1, stamp: 7, whole: true, key: 'a' });
});

test('without the table the row is asked and without the timeline the table is enough', () => {
    const timeline = assignView({ rows: ['a', 'b'], bars: [{ id: 'a', row: 0, left: 50, right: 90 }], byResource: true, table: false });
    assert.deepEqual(timeline.assignTarget({ x: 60, y: 45 }), { id: 'a', row: 0, stamp: 7, whole: false, key: 'a' });
    assert.deepEqual(timeline.assignTarget({ x: 200, y: 65 }), { id: null, row: 1, stamp: 7, whole: true, key: ' 1' });

    const table = assignView({ rows: ['a'], body: false });
    assert.deepEqual(table.assignTarget({ x: 450, y: 45 }), { id: 'a', row: 0, stamp: 7, whole: true, key: 'a' });
    assert.equal(assignView({ rows: ['a'], table: false, body: false }).assignTarget({ x: 10, y: 45 }), null);
});

function selectionView(rows) {
    globalThis.CSS = { escape: x => x };
    const view = Object.assign(Object.create(GanttView.prototype), { drawOverlay() {}, applySelection() {}, sent: [], selectionTurn: 0, track() {} });
    view.rows = rows;
    view.stamp = 1;
    view.data = () => ({ rowStamp: view.stamp });
    view.columns = () => ['Name', 'Start', 'Finish'];
    view.rowElement = id => (view.rows.includes(id) ? { dataset: { id }, getAttribute: () => String(view.rows.indexOf(id) + 2) } : null);
    view.root = { querySelector: x => {
        const row = Number(/aria-rowindex="(\d+)"/.exec(x)?.[1] ?? 1) - 2;
        return view.rows[row] === undefined ? null : { dataset: { id: view.rows[row] }, getAttribute: () => String(row + 2) };
    } };
    view.call = (_, payload) => view.sent.push(payload);
    view.selection = { tasks: new Set(), excluded: new Set(), from: -1, to: -1, stamp: null, active: null, anchor: null, links: new Set(), rows: false, cols: null, focusCell: null };
    return view;
}

test('rows chosen by a range keep their tasks and their anchor when the rows move', () => {
    const view = selectionView(['a', 'b', 'c', 'd', 'e']);
    view.selectTask('b', 1, {});
    view.selectTask('c', 2, { shiftKey: true });

    view.rows = ['a', 'd', 'b', 'c', 'e'];
    view.stamp = 2;
    assert.equal(view.selectionPayload().stamp, 1);
    view.selectFromHost(['b', 'c'], [], 'c', 'Name', true, -1, 2, 3, view.selectionTurn);

    const { tasks, from, active, anchor, rows } = view.selection;
    assert.deepEqual([[...tasks], from, active.row, anchor.id, anchor.row, rows], [['b', 'c'], -1, 3, 'b', 2, true]);
    assert.equal(view.selectionPayload().stamp, 2);
});

test('a range of cells follows its rows and drops its columns only when the rows are apart', () => {
    const view = selectionView(['a', 'b', 'c', 'd']);
    view.selectCell('c', 2, 'Start', {});
    view.selectCell('b', 1, 'Finish', { shiftKey: true });

    view.rows = ['n', 'a', 'b', 'c', 'd'];
    view.stamp = 2;
    view.selectFromHost(['b', 'c'], [], 'c', 'Start', false, -1, 2, 3, view.selectionTurn);

    assert.deepEqual([view.selection.from, view.selection.to, view.selection.cols, view.selection.focusCell], [3, 2, ['Start', 'Finish'], { row: 2, col: 'Finish' }]);
    assert.deepEqual([view.selection.active.row, view.selection.anchor.row, view.selectionPayload().stamp], [3, 3, 2]);

    view.selectFromHost(['b', 'c'], [], 'c', 'Start', false, -1, -1, -1, view.selectionTurn);
    assert.deepEqual([view.selection.from, view.selection.cols], [-1, null]);
});

test('a selection sent again does not replace a newer one', () => {
    const view = selectionView(['a', 'b', 'c']);
    view.selectTask('a', 0, {});
    const turn = view.selectionTurn;
    view.selectTask('c', 2, {});

    view.selectFromHost(['a'], [], 'a', 'Name', true, -1, 0, 0, turn);
    assert.deepEqual([...view.selection.tasks], ['c']);

    view.selectFromHost(['a'], [], 'a', 'Name', true, -1, -1, -1, null);
    assert.deepEqual([...view.selection.tasks], ['a']);
});

test('names with a separator are read as one of the resources', () => {
    const names = ['Acme, Inc.', 'Bob', 'Acme, Inc., Ltd.'];
    const read = text => [...assignedUnits(text, [',', ';'], names)];
    assert.deepEqual(read('Acme, Inc.,Bob'), [['ACME, INC.', ''], ['BOB', '']]);
    assert.deepEqual(read('bob; acme, inc.[50%]'), [['BOB', ''], ['ACME, INC.', '[50%]']]);
    assert.deepEqual(read('Acme, Inc., Ltd., Bob'), [['ACME, INC., LTD.', ''], ['BOB', '']]);
    assert.deepEqual(read('Acme, Bob, Inc'), [['ACME', ''], ['BOB', ''], ['INC', '']]);
    assert.deepEqual(read(', Bob ,, Acme, Inc. ;'), [['BOB', ''], ['ACME, INC.', '']]);
});
