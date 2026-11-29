const ZoomSettle = 150;
const ScrollSettle = 150;
const WheelStep = 1.1;
const KeyZoomStep = 1.25;
const DragThreshold = 4;
const TouchSlop = 8;
const LongPress = 400;
const EdgeZone = 40;
const EdgeStep = 16;
const ReasonDuration = 3000;
const AnswerLimit = 60000;
const AllRejections = 2147483647;
const EdgeWidth = 6;
const NarrowBar = 18;
const ConnectorGap = 10;
const ConnectorRadius = 5;
const TouchConnectorRadius = 12;
const LinkHit = 5;
const TouchLinkHit = 12;
const BarRatio = 0.6;
const MarkRatio = 0.3;
const CoarseDayWidth = 6;
const UnixDay = 719162;
const DayMilliseconds = 86400000;
const SearchLimit = 3660;
const Selected = 'mussel-gantt-selected';
const InputSelector = 'input, textarea, select, button, [contenteditable]:not([contenteditable="false" i])';
const SvgNamespace = 'http://www.w3.org/2000/svg';
const Permission = { dates: 1, progress: 2, dependencies: 4, other: 8, all: 15 };
const ElementKind = { bar: 0, row: 1, dependency: 2, background: 3 };
const LinkTypeNames = ['FS', 'SS', 'FF', 'SF'];

export function band(width, limits) {
    for (let i = 0; i < limits.length; i++) {
        if (width >= limits[i]) {
            return i;
        }
    }

    return limits.length;
}

export function hiddenRows(baseWidth, width, limits) {
    const from = band(baseWidth, limits);
    const to = band(width, limits);
    return {
        lower: to > from,
        upper: (from <= 1) && (to >= 2)
    };
}

export function shiftRange(flowWidth, viewport) {
    return Math.max(0, flowWidth - viewport);
}

export function clampShift(value, max) {
    return Math.max(0, Math.min(max, value));
}

export function revealShift(shift, cellLeft, cellWidth, viewport) {
    if (cellLeft < shift) {
        return cellLeft;
    }

    if (cellLeft + cellWidth > shift + viewport) {
        return Math.max(0, Math.min(cellLeft, cellLeft + cellWidth - viewport));
    }

    return shift;
}

export function visibleRange(view) {
    const { top, height, left, width, rowHeight, dayWidth, rows, days } = view;
    return {
        first: Math.max(0, Math.floor(top / rowHeight)),
        last: Math.min(rows - 1, Math.ceil((top + height) / rowHeight) - 1),
        dayFirst: Math.max(0, Math.floor(left / dayWidth)),
        dayLast: Math.min(days - 1, Math.ceil((left + width) / dayWidth) - 1)
    };
}

export function covers(window, visible) {
    return (visible.first >= window.first) && (visible.last <= window.last) &&
        (visible.dayFirst >= window.dayFirst) && (visible.dayLast <= window.dayLast);
}

export function windowFor(visible) {
    const rows = Math.ceil((visible.last - visible.first + 1) / 2);
    const days = Math.max(1, visible.dayLast - visible.dayFirst + 1);
    return {
        first: Math.max(0, visible.first - rows),
        last: visible.last + rows,
        dayFirst: Math.max(0, visible.dayFirst - days),
        dayLast: visible.dayLast + days
    };
}

export function weekday(day) {
    return (((day + 1) % 7) + 7) % 7;
}

export function createCalendar(info) {
    const off = new Set(info?.off ?? [0, 6]);
    const days = new Map();
    const list = info?.days ?? [];
    for (let i = 0; i + 1 < list.length; i += 2) {
        days.set(list[i], list[i + 1]);
    }

    const working = [0, 1, 2, 3, 4, 5, 6].some(x => !off.has(x)) || [...days.values()].includes(2);
    const isWorking = day => {
        if (!working) {
            return true;
        }

        const kind = days.get(day);
        return kind === undefined ? !off.has(weekday(day)) : kind === 2;
    };
    const step = (day, direction, count) => {
        let current = day;
        let left = count;
        for (let i = 0; (left > 0) && (i < SearchLimit * Math.max(1, count)); i++) {
            current += direction;
            if (isWorking(current)) {
                left--;
            }
        }

        return current;
    };
    const calendar = {
        isWorking,
        next: day => (isWorking(day) ? day : step(day, 1, 1)),
        previous: day => (isWorking(day) ? day : step(day, -1, 1)),
        add: (day, count) => {
            if (count === 0) {
                return isWorking(day) ? day : step(day, 1, 1);
            }

            return count > 0 ? step(day, 1, count) : step(day, -1, -count);
        },
        count: (from, to) => {
            let count = 0;
            for (let day = from; day <= to; day++) {
                if (isWorking(day)) {
                    count++;
                }
            }

            return count;
        }
    };
    calendar.finishOf = (start, duration) => (isWorking(start) ? calendar.add(start, duration - 1) : calendar.add(start, duration));
    return calendar;
}

export function moveDates(calendar, task, delta, calendarDays) {
    if (delta === 0) {
        return { start: task.start, finish: task.finish };
    }

    let start = task.start + delta;
    if (calendarDays) {
        return { start, finish: task.milestone ? start : task.finish + delta };
    }

    if (!calendar.isWorking(start)) {
        start = delta > 0 ? calendar.next(start) : calendar.previous(start);
    }

    if (task.milestone) {
        return { start, finish: start };
    }

    if (task.group) {
        return { start, finish: task.finish + (start - task.start) };
    }

    return moveTo(calendar, task, start);
}

export function moveTo(calendar, task, start) {
    if (task.milestone) {
        return { start, finish: start };
    }

    const duration = calendar.count(task.start, task.finish);
    return { start, finish: duration > 0 ? calendar.finishOf(start, duration) : start + (task.finish - task.start) };
}

export function startDates(calendar, task, day, calendarDays) {
    const last = (calendarDays || calendar.isWorking(task.finish)) ? task.finish : calendar.previous(task.finish);
    return { start: Math.min(calendarDays ? day : calendar.next(day), last), finish: task.finish };
}

export function finishDates(calendar, task, day, calendarDays) {
    const first = (calendarDays || calendar.isWorking(task.start)) ? task.start : calendar.next(task.start);
    return { start: task.start, finish: Math.max(calendarDays ? day : calendar.previous(day), first) };
}

export function progressAt(calendar, task, position) {
    const duration = calendar.count(task.start, task.finish);
    if (duration <= 0) {
        const span = task.finish + 1 - task.start;
        return Math.max(0, Math.min(100, Math.round((position - task.start) * 100 / span)));
    }

    const day = Math.floor(position);
    if (day < task.start) {
        return 0;
    }

    if (day > task.finish) {
        return 100;
    }

    let worked = calendar.count(task.start, day - 1);
    if (calendar.isWorking(day)) {
        worked += position - day;
    }

    return Math.max(0, Math.min(100, Math.round(worked * 100 / duration)));
}

export function donePosition(calendar, task, progress) {
    const left = task.start;
    const right = task.finish + 1;
    if (progress <= 0) {
        return left;
    }

    if (progress >= 100) {
        return right;
    }

    const duration = calendar.count(task.start, task.finish);
    if (duration <= 0) {
        return left + ((right - left) * progress / 100);
    }

    const whole = Math.floor(duration * progress / 100);
    const fraction = ((duration * progress) % 100) / 100;
    const first = calendar.add(task.start, 0);
    const edge = fraction === 0 ? calendar.add(first, whole - 1) + 1 : calendar.add(first, whole) + fraction;
    return Math.max(left, Math.min(right, edge));
}

export function dateParts(day) {
    const date = new Date((day - UnixDay) * DayMilliseconds);
    return { y: date.getUTCFullYear(), m: date.getUTCMonth() + 1, d: date.getUTCDate(), w: weekday(day) };
}

function pad(value, length) {
    return String(value).padStart(length, '0');
}

export function formatDate(day, texts) {
    const parts = dateParts(day);
    const pattern = texts.datePattern ?? 'yyyy/MM/dd';
    const text = pattern.replace(/'[^']*'|"[^"]*"|\\.|\/|y+|M+|d+|g+/g, token => {
        switch (token[0]) {
            case "'":
            case '"':
                return token.slice(1, -1);
            case '\\':
                return token[1];
            case '/':
                return texts.dateSeparator ?? '/';
            case 'y':
                return token.length === 1 ? String(parts.y % 100) : token.length === 2 ? pad(parts.y % 100, 2) : pad(parts.y, token.length);
            case 'M':
                if (token.length >= 4) {
                    return texts.monthNames?.[parts.m - 1] ?? String(parts.m);
                }

                if (token.length === 3) {
                    return texts.abbreviatedMonthNames?.[parts.m - 1] ?? String(parts.m);
                }

                return token.length === 2 ? pad(parts.m, 2) : String(parts.m);
            case 'd':
                if (token.length >= 3) {
                    return texts.dayNames?.[parts.w] ?? '';
                }

                return token.length === 2 ? pad(parts.d, 2) : String(parts.d);
            default:
                return texts.eraName ?? '';
        }
    });
    return fill(texts.dateWithDay ?? '{0}', text, texts.dayNames?.[parts.w] ?? '');
}

export function fill(format, ...values) {
    return format.replace(/\{\{|\}\}|\{(\d+)\}/g, (token, index) => {
        if (token === '{{') {
            return '{';
        }

        if (token === '}}') {
            return '}';
        }

        return String(values[Number(index)] ?? '');
    });
}

export function keyName(e, mac) {
    const key = e.key;
    if (!key || ['Control', 'Shift', 'Alt', 'Meta', 'Unidentified', 'Process', 'Dead', 'AltGraph'].includes(key)) {
        return null;
    }

    const ctrl = mac ? e.metaKey : e.ctrlKey;
    if (mac ? e.ctrlKey : e.metaKey) {
        return null;
    }

    const code = e.code ?? '';
    let name;
    if (/^Key[A-Z]$/.test(code)) {
        name = code.slice(3);
    } else if (/^Digit[0-9]$/.test(code)) {
        name = code.slice(5);
    } else if ((code === 'NumpadAdd') || (key === '+') || ((ctrl || e.altKey) && ((code === 'Equal') || (key === '=')))) {
        name = 'Plus';
    } else if ((code === 'NumpadSubtract') || (key === '-') || ((ctrl || e.altKey) && ((code === 'Minus') || (key === '_')))) {
        name = 'Minus';
    } else if ((code === 'NumpadMultiply') || (key === '*')) {
        name = 'Multiply';
    } else if ((key === ' ') || (code === 'Space')) {
        name = 'Space';
    } else if (key === 'Esc') {
        name = 'Escape';
    } else if (key === 'Apps') {
        name = 'ContextMenu';
    } else {
        name = key.length === 1 ? key.toUpperCase() : key;
    }

    const parts = [];
    if (ctrl) {
        parts.push('Ctrl');
    }

    if (e.altKey) {
        parts.push('Alt');
    }

    if (e.shiftKey) {
        parts.push('Shift');
    }

    parts.push(name);
    return parts.join('+');
}

export function commandKey(name) {
    const lower = name.toLowerCase();
    return /(^|\+)(plus|minus|multiply)$/.test(lower) ? lower.replace('shift+', '') : lower;
}

export function pathPoints(d) {
    const points = [];
    let x = 0;
    let y = 0;
    for (const match of d.matchAll(/([MLHV])\s*(-?\d*\.?\d+(?:e[-+]?\d+)?)(?:[\s,]+(-?\d*\.?\d+(?:e[-+]?\d+)?))?/gi)) {
        const command = match[1].toUpperCase();
        if ((command === 'M') || (command === 'L')) {
            x = Number(match[2]);
            y = Number(match[3] ?? y);
        } else if (command === 'H') {
            x = Number(match[2]);
        } else {
            y = Number(match[2]);
        }

        points.push({ x, y });
    }

    return points;
}

export function polylineDistance(points, px, py) {
    let best = Infinity;
    for (let i = 1; i < points.length; i++) {
        const a = points[i - 1];
        const b = points[i];
        const dx = b.x - a.x;
        const dy = b.y - a.y;
        const length = (dx * dx) + (dy * dy);
        const t = length === 0 ? 0 : Math.max(0, Math.min(1, (((px - a.x) * dx) + ((py - a.y) * dy)) / length));
        best = Math.min(best, Math.hypot(px - (a.x + (t * dx)), py - (a.y + (t * dy))));
    }

    return best;
}

export function linkType(fromEnd, toEnd) {
    if (fromEnd === 'finish') {
        return toEnd === 'start' ? 0 : 2;
    }

    return toEnd === 'start' ? 1 : 3;
}

export function typeEnds(type) {
    return {
        from: (type === 0) || (type === 2) ? 'finish' : 'start',
        to: (type === 0) || (type === 1) ? 'start' : 'finish'
    };
}

export function connectReason(targets, id, type, successorIsGroup, permissions, texts) {
    const kind = targets?.targets?.[id];
    if (kind) {
        return fill(texts?.reasons?.[kind] ?? '{0}', targets.numbers?.[id] ?? '');
    }

    if (successorIsGroup && ((type === 2) || (type === 3))) {
        return texts?.reasons?.groupSuccessor ?? '';
    }

    if ((permissions & Permission.dependencies) === 0) {
        return texts?.reasons?.notAllowed ?? '';
    }

    return null;
}

export function nextMenuIndex(entries, index, step) {
    const count = entries.length;
    const start = index < 0 ? (step > 0 ? -1 : count) : index;
    for (let i = 1; i <= count; i++) {
        const next = (((start + (step * i)) % count) + count) % count;
        if (entries[next]?.name && entries[next].enabled) {
            return next;
        }
    }

    return -1;
}

export function edgeScroll(position, low, high) {
    if (position < low + EdgeZone) {
        return -Math.ceil(EdgeStep * Math.min(1, (low + EdgeZone - position) / EdgeZone));
    }

    if (position > high - EdgeZone) {
        return Math.ceil(EdgeStep * Math.min(1, (position - (high - EdgeZone)) / EdgeZone));
    }

    return 0;
}

export function attach(root, dotnet, options) {
    const view = new GanttView(root, dotnet, options);
    return {
        dispose: () => view.dispose(),
        scrollTo: (x, top) => view.scrollTo(x, top),
        setState: state => view.setState(state),
        setCalendar: calendar => view.setCalendar(calendar),
        setTexts: texts => view.setTexts(texts),
        setCommands: commands => view.setCommands(commands),
        select: (tasks, links, active, column, rows) => view.selectFromHost(tasks, links, active, column, rows),
        showReason: text => view.showReason(text),
        writeClipboard: text => view.writeClipboard(text),
        openDependency: info => view.openDependency(info),
        zoomCommand: name => view.zoomCommand(name),
        reveal: (day, row, end) => view.reveal(day, row, end)
    };
}

function wheelDelta(e, size) {
    if (e.deltaMode === 1) {
        return 16;
    }

    return e.deltaMode === 2 ? size : 1;
}

function svg(name, className) {
    const element = document.createElementNS(SvgNamespace, name);
    if (className) {
        element.setAttribute('class', className);
    }

    return element;
}

function html(name, className, text) {
    const element = document.createElement(name);
    if (className) {
        element.className = className;
    }

    if (text !== undefined) {
        element.textContent = text;
    }

    return element;
}

function linkKey(predecessor, successor) {
    return `${predecessor}\n${successor}`;
}

function splitKey(key) {
    const index = key.indexOf('\n');
    return [key.slice(0, index), key.slice(index + 1)];
}

function sameText(a, b) {
    const normalize = text => (text ?? '').replace(/\r\n?/g, '\n').replace(/\n$/, '');
    return normalize(a) === normalize(b);
}

function emptySelection() {
    return { tasks: new Set(), excluded: new Set(), from: -1, to: -1, active: null, anchor: null, links: new Set(), rows: false, cols: null };
}

class GanttView {
    constructor(root, dotnet, options) {
        this.root = root;
        this.dotnet = dotnet;
        this.options = options;
        this.scroller = root.querySelector('.mussel-gantt-scroller');
        this.shift = 0;
        this.maxShift = 0;
        this.requested = null;
        this.frame = 0;
        this.scrollTimer = 0;
        this.zoom = null;
        this.live = null;
        this.disposed = false;
        this.listeners = [];
        this.origin = Number(root.dataset.origin);
        this.calendar = createCalendar(null);
        this.texts = {};
        this.state = { readOnly: true, wait: false, clicks: false, dependencies: true };
        this.commandMap = new Map();
        this.commandList = [];
        this.selection = emptySelection();
        this.marked = [];
        this.pending = [];
        this.commits = Promise.resolve();
        this.chain = Promise.resolve();
        this.inFlight = new Set();
        this.rejections = 0;
        this.waiting = false;
        this.press = null;
        this.drag = null;
        this.linking = null;
        this.hovered = null;
        this.hoverFrame = 0;
        this.pointer = null;
        this.edgeFrame = 0;
        this.reason = null;
        this.menu = null;
        this.dialog = null;
        this.copiedText = null;
        this.touches = new Map();
        this.pinch = null;
        this.pointerType = 'mouse';
        this.mac = /Mac|iPhone|iPad/.test(navigator.platform ?? '');
        this.observer = new MutationObserver(() => this.rendered());
        this.observer.observe(root, { attributes: true, attributeFilter: ['data-render'] });
        this.resizer = new ResizeObserver(() => {
            this.layout();
            this.request();
        });
        this.resizer.observe(this.scroller);
        this.listen(this.scroller, 'scroll', () => this.scrolled(), { passive: true });
        this.listen(this.scroller, 'wheel', e => this.wheel(e), { passive: false });
        this.listen(root, 'pointerdown', e => this.down(e));
        this.listen(root, 'pointermove', e => this.hover(e));
        this.listen(root, 'pointerleave', () => this.setHovered(null));
        this.listen(root, 'click', e => this.click(e));
        this.listen(root, 'dblclick', e => this.doubleClick(e));
        this.listen(root, 'contextmenu', e => this.contextMenu(e));
        this.listen(root, 'keydown', e => this.keyDown(e));
        this.listen(root, 'focusout', e => this.focusOut(e));
        this.listen(root, 'pointerover', e => this.cellTitle(e));
        this.listen(root, 'scroll', e => this.barScrolled(e), { capture: true, passive: true });
        this.listen(document, 'paste', e => this.paste(e));
        this.listen(document, 'pointerdown', e => this.outsideDown(e), { capture: true });
        this.listen(window, 'blur', () => {
            this.cancelDrag();
            this.closeMenu();
        });
        this.ensureLayers();
        this.layout();
        this.scroller.scrollLeft = options.scrollX;
        this.scroller.scrollTop = options.scrollTop;
        this.request();
        root.setAttribute('data-attached', '');
    }

    listen(target, type, handler, options) {
        target.addEventListener(type, handler, options);
        this.listeners.push(() => target.removeEventListener(type, handler, options));
    }

    dispose() {
        this.disposed = true;
        for (const remove of this.listeners) {
            remove();
        }

        this.listeners = [];
        this.observer.disconnect();
        this.resizer.disconnect();
        cancelAnimationFrame(this.frame);
        cancelAnimationFrame(this.hoverFrame);
        cancelAnimationFrame(this.edgeFrame);
        clearTimeout(this.scrollTimer);
        clearTimeout(this.press?.timer);
        if (this.zoom) {
            clearTimeout(this.zoom.timer);
        }

        this.hideReason();
        this.closeMenu();
        this.closeDialog();
        this.live?.cleanup?.();
    }

    call(method, ...args) {
        if (this.disposed) {
            return Promise.resolve();
        }

        return this.dotnet.invokeMethodAsync(method, ...args).catch(() => { });
    }

    answered(promise) {
        let timer = 0;
        const limit = new Promise((_, reject) => {
            timer = setTimeout(() => reject(new Error('No answer')), AnswerLimit);
        });
        return Promise.race([promise, limit]).finally(() => clearTimeout(timer));
    }

    track(promise) {
        this.inFlight.add(promise);
        promise.finally(() => this.inFlight.delete(promise)).catch(() => { });
        return promise;
    }

    async idle() {
        while (this.inFlight.size > 0) {
            await Promise.allSettled([...this.inFlight]);
        }
    }

    part(name) {
        return this.root.querySelector(`.mussel-gantt-${name}`);
    }

    data() {
        const d = this.root.dataset;
        return {
            origin: Number(d.origin),
            days: Number(d.days),
            dayWidth: Number(d.dayWidth),
            rowHeight: Number(d.rowHeight),
            rows: Number(d.rows),
            version: Number(d.version),
            window: { first: Number(d.first), last: Number(d.last), dayFirst: Number(d.firstDay), dayLast: Number(d.lastDay) }
        };
    }

    setState(state) {
        this.state = state;
        if (state.readOnly) {
            this.cancelDrag();
            this.cancelLinking();
        }

        this.drawOverlay();
    }

    setCalendar(info) {
        this.calendar = createCalendar(info);
    }

    setTexts(texts) {
        this.texts = texts;
    }

    setCommands(commands) {
        this.commandList = commands;
        this.commandMap = new Map();
        for (const command of commands) {
            for (const key of command.keys) {
                this.commandMap.set(commandKey(key), command);
            }
        }
    }

    command(name) {
        return this.commandList.find(x => x.name === name);
    }

    tableWidth() {
        const table = this.part('table');
        return table && this.part('body') ? table.offsetWidth : 0;
    }

    visible() {
        const d = this.data();
        return visibleRange({
            top: this.scroller.scrollTop,
            height: Math.max(0, this.scroller.clientHeight - (d.rowHeight * 2)),
            left: this.scroller.scrollLeft,
            width: Math.max(0, this.scroller.clientWidth - this.tableWidth()),
            rowHeight: d.rowHeight,
            dayWidth: d.dayWidth,
            rows: d.rows,
            days: d.days
        });
    }

    request() {
        if (this.disposed || this.zoom) {
            return;
        }

        const d = this.data();
        const visible = this.visible();
        if (covers(this.requested ?? d.window, visible)) {
            return;
        }

        const next = windowFor(visible);
        this.requested = next;
        this.call('SetWindow', d.origin, next.first, next.last, next.dayFirst, next.dayLast);
    }

    scrolled() {
        if (!this.frame) {
            this.frame = requestAnimationFrame(() => {
                this.frame = 0;
                this.request();
            });
        }

        clearTimeout(this.scrollTimer);
        this.scrollTimer = setTimeout(() => {
            const d = this.data();
            this.call('ScrolledAsync', d.origin, this.scroller.scrollLeft / d.dayWidth, this.scroller.scrollTop);
        }, ScrollSettle);
    }

    scrollTo(x, top) {
        this.scroller.scrollLeft = x;
        this.scroller.scrollTop = top;
        this.request();
    }

    reveal(day, row, end) {
        const d = this.data();
        const width = Math.max(0, this.scroller.clientWidth - this.tableWidth());
        const x = (day - d.origin) * d.dayWidth;
        this.scroller.scrollLeft = end ? x + d.dayWidth - width + (2 * d.dayWidth) : x - (2 * d.dayWidth);
        if (row >= 0) {
            const height = Math.max(0, this.scroller.clientHeight - (d.rowHeight * 2));
            const top = row * d.rowHeight;
            if (top < this.scroller.scrollTop) {
                this.scroller.scrollTop = top;
            } else if (top + d.rowHeight > this.scroller.scrollTop + height) {
                this.scroller.scrollTop = top + d.rowHeight - height;
            }
        }

        this.request();
    }

    rendered() {
        if (this.disposed) {
            return;
        }

        const d = this.data();
        this.requested = null;
        const zoom = this.zoom;
        if (zoom?.sent && (Math.abs(d.dayWidth - zoom.width) < 0.01)) {
            this.endZoom();
            const anchor = zoom.anchor + (zoom.origin - d.origin);
            this.scroller.scrollLeft = (anchor * d.dayWidth) - zoom.offset;
        } else if (d.origin !== this.origin) {
            this.scroller.scrollLeft += (this.origin - d.origin) * d.dayWidth;
        }

        this.origin = d.origin;
        this.settleLive();
        if (this.root.dataset.layout !== this.layoutStamp) {
            this.layout();
        }

        this.ensureLayers();
        this.settlePending();
        this.applySelection();
        this.drawOverlay();
        this.request();
    }

    layout() {
        this.layoutStamp = this.root.dataset.layout;
        const bar = this.part('tablebar');
        const corner = this.part('corner');
        const clip = corner?.querySelector('.mussel-gantt-flowclip');
        const flow = corner?.querySelector('.mussel-gantt-flow');
        if (!bar || !clip || !flow) {
            this.maxShift = 0;
            this.applyShift(0);
            return;
        }

        this.maxShift = shiftRange(flow.offsetWidth, clip.clientWidth);
        bar.style.setProperty('--mussel-gantt-scrollbar', `${this.scroller.offsetHeight - this.scroller.clientHeight}px`);
        if (this.maxShift > 0) {
            bar.setAttribute('data-shown', '');
            bar.firstElementChild.style.width = `${bar.clientWidth + this.maxShift}px`;
        } else {
            bar.removeAttribute('data-shown');
        }

        this.setShift(this.shift);
    }

    setShift(value) {
        this.applyShift(clampShift(value, this.maxShift));
        const bar = this.part('tablebar');
        if (bar && (Math.abs(bar.scrollLeft - this.shift) > 0.5)) {
            bar.scrollLeft = this.shift;
        }
    }

    applyShift(shift) {
        this.shift = shift;
        for (const name of ['corner', 'table']) {
            this.part(name)?.style.setProperty('--mussel-gantt-shift', `${-shift}px`);
        }
    }

    barScrolled(e) {
        if (e.target?.classList?.contains('mussel-gantt-tablebar')) {
            this.applyShift(clampShift(e.target.scrollLeft, this.maxShift));
        }
    }

    wheel(e) {
        if (e.ctrlKey || e.altKey) {
            if (this.part('body')) {
                e.preventDefault();
                this.wheelZoom(e);
            }

            return;
        }

        if (!e.target.closest('.mussel-gantt-table, .mussel-gantt-corner')) {
            return;
        }

        const scale = wheelDelta(e, this.scroller.clientWidth);
        const dx = (e.shiftKey ? (e.deltaX || e.deltaY) : e.deltaX) * scale;
        if (dx === 0) {
            return;
        }

        e.preventDefault();
        this.setShift(this.shift + dx);
        if (!e.shiftKey && (e.deltaY !== 0)) {
            this.scroller.scrollTop += e.deltaY * scale;
        }
    }

    beginZoom(offset) {
        const d = this.data();
        this.zoom = {
            base: d.dayWidth,
            scale: 1,
            anchor: (this.scroller.scrollLeft + offset) / d.dayWidth,
            offset,
            origin: d.origin,
            timer: 0,
            sent: false,
            width: d.dayWidth
        };
        this.scroller.classList.add('mussel-gantt-zooming');
        return this.zoom;
    }

    wheelZoom(e) {
        if (this.zoom?.sent || this.drag) {
            return;
        }

        if (!this.zoom) {
            const rect = this.scroller.getBoundingClientRect();
            this.beginZoom(Math.max(0, e.clientX - rect.left - this.tableWidth()));
        }

        const zoom = this.zoom;
        const factor = e.deltaY < 0 ? WheelStep : 1 / WheelStep;
        this.scaleZoom(zoom.base * zoom.scale * factor);
        clearTimeout(zoom.timer);
        zoom.timer = setTimeout(() => this.settleZoom(), ZoomSettle);
    }

    scaleZoom(width) {
        const zoom = this.zoom;
        const limited = Math.min(this.options.maxDayWidth, Math.max(this.options.minDayWidth, width));
        zoom.scale = limited / zoom.base;
        this.applyZoom();
    }

    zoomCommand(name) {
        if (this.zoom || !this.part('body')) {
            return;
        }

        const d = this.data();
        const width = Math.max(1, this.scroller.clientWidth - this.tableWidth());
        if (name === 'ZoomToFit') {
            const start = Number(this.root.dataset.projectStart);
            const finish = Number(this.root.dataset.projectFinish);
            const target = Math.min(this.options.maxDayWidth, Math.max(this.options.minDayWidth, width / (finish - start + 3)));
            const zoom = this.beginZoom(0);
            zoom.anchor = start - 1 - d.origin;
            zoom.offset = 0;
            this.scaleZoom(target);
            this.settleZoom(true);
            return;
        }

        const target = name === 'ZoomIn' ? d.dayWidth * KeyZoomStep : name === 'ZoomOut' ? d.dayWidth / KeyZoomStep : this.options.defaultDayWidth;
        this.beginZoom(width / 2);
        this.scaleZoom(target);
        this.settleZoom(true);
    }

    applyZoom() {
        const zoom = this.zoom;
        const origin = `${zoom.anchor * zoom.base}px 0`;
        for (const element of this.root.querySelectorAll('.mussel-gantt-scale, .mussel-gantt-chart')) {
            element.style.transformOrigin = origin;
            element.style.transform = `scaleX(${zoom.scale})`;
        }

        this.scroller.style.setProperty('--mussel-gantt-inverse', String(1 / zoom.scale));
        const hidden = hiddenRows(zoom.base, zoom.base * zoom.scale, this.options.bandLimits);
        this.scroller.classList.toggle('mussel-gantt-hide-lower', hidden.lower);
        this.scroller.classList.toggle('mussel-gantt-hide-upper', hidden.upper);
    }

    settleZoom(force) {
        const zoom = this.zoom;
        if (!zoom) {
            return;
        }

        const width = zoom.base * zoom.scale;
        if ((Math.abs(zoom.scale - 1) < 1e-6) && !force) {
            this.endZoom();
            return;
        }

        if (Math.abs(zoom.scale - 1) < 1e-6) {
            this.endZoom();
            this.scroller.scrollLeft = (zoom.anchor * zoom.base) - zoom.offset;
            return;
        }

        const span = Math.max(1, (this.scroller.clientWidth - this.tableWidth()) / width);
        const left = zoom.anchor - (zoom.offset / width);
        const first = Math.floor(left);
        const last = Math.ceil(left + span);
        const days = last - first + 1;
        zoom.sent = true;
        zoom.width = Math.round(width * 100) / 100;
        this.call('ZoomAsync', zoom.origin, width, Math.max(0, first - days), last + days).then(applied => {
            if ((this.zoom !== zoom) || (typeof applied !== 'number')) {
                return;
            }

            zoom.width = applied;
            if (Math.abs(this.data().dayWidth - applied) < 0.01) {
                this.rendered();
            }
        });
    }

    endZoom() {
        const zoom = this.zoom;
        if (zoom) {
            clearTimeout(zoom.timer);
        }

        this.zoom = null;
        for (const element of this.root.querySelectorAll('.mussel-gantt-scale, .mussel-gantt-chart')) {
            element.style.transform = '';
            element.style.transformOrigin = '';
        }

        this.scroller.style.removeProperty('--mussel-gantt-inverse');
        this.scroller.classList.remove('mussel-gantt-zooming', 'mussel-gantt-hide-lower', 'mussel-gantt-hide-upper');
    }

    ensureLayers() {
        const overlay = this.part('overlay');
        if (overlay === this.overlay) {
            return;
        }

        this.overlay = overlay;
        this.layers = {};
        if (!overlay) {
            return;
        }

        for (const name of ['links', 'targets', 'ghosts', 'temp', 'handles']) {
            const layer = svg('g', `mussel-gantt-layer-${name}`);
            overlay.append(layer);
            this.layers[name] = layer;
        }
    }

    point(e) {
        const body = this.part('body');
        const rect = body.getBoundingClientRect();
        return { x: e.clientX - rect.left, y: e.clientY - rect.top };
    }

    clientOf(x, y) {
        const rect = this.part('body').getBoundingClientRect();
        return { x: rect.left + x, y: rect.top + y };
    }

    barElement(id) {
        return this.root.querySelector(`.mussel-gantt-chart .mussel-gantt-task[data-id="${CSS.escape(id)}"]`);
    }

    rowElement(id) {
        return this.root.querySelector(`.mussel-gantt-table .mussel-gantt-row[data-id="${CSS.escape(id)}"]`);
    }

    taskOf(bar) {
        const d = bar.dataset;
        return {
            id: d.id,
            element: bar,
            row: Number(d.row),
            start: Number(d.start),
            finish: Number(d.finish),
            progress: Number(d.progress ?? 0),
            permissions: d.perm === undefined ? Permission.all : Number(d.perm),
            group: bar.classList.contains('mussel-gantt-group'),
            milestone: bar.classList.contains('mussel-gantt-milestone'),
            dot: bar.classList.contains('mussel-gantt-dot')
        };
    }

    geometry(task) {
        const d = this.data();
        const top = task.row * d.rowHeight;
        const middle = top + (d.rowHeight / 2);
        if (task.milestone || task.dot) {
            const center = ((task.start - d.origin) * d.dayWidth) + (d.dayWidth / 2);
            const half = d.rowHeight * MarkRatio;
            return { left: center - half, right: center + half, top: middle - half, bottom: middle + half, middle, rowTop: top };
        }

        const height = d.rowHeight * BarRatio;
        return {
            left: (task.start - d.origin) * d.dayWidth,
            right: (task.finish + 1 - d.origin) * d.dayWidth,
            top: middle - (height / 2),
            bottom: middle + (height / 2),
            middle,
            rowTop: top
        };
    }

    rowAt(y) {
        const d = this.data();
        return Math.floor(y / d.rowHeight);
    }

    barAtRow(row) {
        return this.root.querySelector(`.mussel-gantt-chart .mussel-gantt-task[data-row="${row}"][data-id]`);
    }

    editable() {
        return !this.state.readOnly && !this.waiting;
    }

    allows(task, permission) {
        return !this.state.readOnly && ((task.permissions & permission) === permission);
    }

    hitTest(p, touch) {
        const row = this.rowAt(p.y);
        const d = this.data();
        const handle = this.linkHandleAt(p, touch);
        if (handle) {
            return handle;
        }

        const bar = this.barAtRow(row);
        if (bar) {
            const task = this.taskOf(bar);
            const zone = this.zoneOf(task, p, touch);
            if (zone) {
                return { kind: 'bar', task, zone };
            }
        }

        const link = this.linkAt(p, touch);
        if (link) {
            return { kind: 'link', ...link };
        }

        if ((row === d.rows - 1) && !this.state.readOnly && !bar) {
            return { kind: 'empty', row };
        }

        return { kind: 'background', row };
    }

    zoneOf(task, p, touch) {
        const g = this.geometry(task);
        const radius = touch ? TouchConnectorRadius : ConnectorRadius;
        const linking = this.state.dependencies && this.allows(task, Permission.dependencies) && (!touch || this.isSelected(task.id, task.row));
        if (linking) {
            if (Math.hypot(p.x - (g.left - ConnectorGap), p.y - g.middle) <= radius) {
                return 'link-start';
            }

            if (Math.hypot(p.x - (g.right + ConnectorGap), p.y - g.middle) <= radius) {
                return 'link-finish';
            }
        }

        if ((p.x < g.left - 2) || (p.x > g.right + 2) || (p.y < g.rowTop) || (p.y > g.rowTop + this.data().rowHeight)) {
            return null;
        }

        const normal = !task.group && !task.milestone;
        if (normal && this.allows(task, Permission.progress)) {
            const done = this.doneX(task, g);
            if ((Math.abs(p.x - done) <= (touch ? 10 : 5)) && (p.y >= g.bottom - (touch ? 10 : 5))) {
                return 'progress';
            }
        }

        if (normal && !task.dot && this.allows(task, Permission.dates)) {
            const width = g.right - g.left;
            const edge = width < NarrowBar ? width / 3 : EdgeWidth;
            if (p.x <= g.left + edge) {
                return 'start';
            }

            if (p.x >= g.right - edge) {
                return 'finish';
            }
        }

        return this.allows(task, Permission.dates) ? 'move' : 'select';
    }

    doneX(task, g = this.geometry(task)) {
        if (task.dot) {
            return g.left + ((g.right - g.left) * task.progress / 100);
        }

        return (donePosition(this.calendar, task, task.progress) - this.data().origin) * this.data().dayWidth;
    }

    links() {
        return [...this.root.querySelectorAll('.mussel-gantt-chart .mussel-gantt-link')];
    }

    linkAt(p, touch) {
        let best = null;
        const limit = touch ? TouchLinkHit : LinkHit;
        for (const path of this.links()) {
            const distance = polylineDistance(pathPoints(path.getAttribute('d') ?? ''), p.x, p.y);
            if ((distance <= limit) && (!best || (distance < best.distance))) {
                best = { distance, path, predecessor: path.dataset.from, successor: path.dataset.to, type: Number(path.dataset.type ?? 0) };
            }
        }

        return best;
    }

    linkHandleAt(p, touch) {
        if (this.state.readOnly || (this.selection.links.size !== 1)) {
            return null;
        }

        const [predecessor, successor] = splitKey([...this.selection.links][0]);
        const path = this.linkPath(predecessor, successor);
        if (!path) {
            return null;
        }

        const points = pathPoints(path.getAttribute('d') ?? '');
        const radius = touch ? TouchConnectorRadius : ConnectorRadius + 1;
        const type = Number(path.dataset.type ?? 0);
        const first = points[0];
        const last = points[points.length - 1];
        if (touch && this.removeAt(last, p)) {
            return { kind: 'remove', predecessor, successor };
        }

        if (first && (Math.hypot(p.x - first.x, p.y - first.y) <= radius) && this.allowsId(predecessor, Permission.dependencies)) {
            return { kind: 'reconnect', predecessor, successor, type, moving: 'predecessor' };
        }

        if (last && (Math.hypot(p.x - last.x, p.y - last.y) <= radius) && this.allowsId(successor, Permission.dependencies)) {
            return { kind: 'reconnect', predecessor, successor, type, moving: 'successor' };
        }

        return null;
    }

    removeAt(last, p) {
        return last && (Math.hypot(p.x - (last.x - 14), p.y - (last.y - 14)) <= TouchConnectorRadius);
    }

    allowsId(id, permission) {
        const bar = this.barElement(id);
        return bar ? this.allows(this.taskOf(bar), permission) : !this.state.readOnly;
    }

    linkPath(predecessor, successor) {
        return this.root.querySelector(`.mussel-gantt-chart .mussel-gantt-link[data-from="${CSS.escape(predecessor)}"][data-to="${CSS.escape(successor)}"]`);
    }

    isSelected(id, row) {
        const s = this.selection;
        if (s.excluded.has(id)) {
            return false;
        }

        if (s.tasks.has(id)) {
            return true;
        }

        return (s.from >= 0) && (row >= Math.min(s.from, s.to)) && (row <= Math.max(s.from, s.to));
    }

    columns() {
        return [...this.root.querySelectorAll('.mussel-gantt-corner .mussel-gantt-colhead')].map(x => x.dataset.col);
    }

    applySelection() {
        const s = this.selection;
        for (const element of this.marked) {
            element.classList.remove('mussel-gantt-active', 'mussel-gantt-range');
        }

        this.marked = [];
        for (const row of this.root.querySelectorAll('.mussel-gantt-table .mussel-gantt-row')) {
            const id = row.dataset.id;
            const index = Number(row.getAttribute('aria-rowindex')) - 2;
            row.classList.toggle(Selected, s.rows && (id !== undefined) && this.isSelected(id, index));
        }

        for (const bar of this.root.querySelectorAll('.mussel-gantt-chart .mussel-gantt-task[data-id]')) {
            bar.classList.toggle(Selected, this.isSelected(bar.dataset.id, Number(bar.dataset.row)));
        }

        if (!s.active) {
            return;
        }

        const columns = this.columns();
        const activeRow = this.activeRowElement();
        if (!s.rows && s.cols && (s.from >= 0)) {
            const low = Math.min(s.from, s.to);
            const high = Math.max(s.from, s.to);
            const left = Math.min(columns.indexOf(s.cols[0]), columns.indexOf(s.cols[1]));
            const right = Math.max(columns.indexOf(s.cols[0]), columns.indexOf(s.cols[1]));
            for (const row of this.root.querySelectorAll('.mussel-gantt-table .mussel-gantt-row')) {
                const index = Number(row.getAttribute('aria-rowindex')) - 2;
                if ((index < low) || (index > high)) {
                    continue;
                }

                for (const cell of row.querySelectorAll('.mussel-gantt-cell')) {
                    const column = columns.indexOf(cell.dataset.col);
                    if ((column >= left) && (column <= right)) {
                        cell.classList.add('mussel-gantt-range');
                        this.marked.push(cell);
                    }
                }
            }
        }

        const cell = activeRow?.querySelector(`.mussel-gantt-cell[data-col="${CSS.escape(s.active.col ?? '')}"]`);
        if (cell) {
            cell.classList.add('mussel-gantt-active');
            this.marked.push(cell);
        }
    }

    activeRowElement() {
        const active = this.selection.active;
        if (!active) {
            return null;
        }

        if (active.id) {
            return this.rowElement(active.id);
        }

        return this.root.querySelector(`.mussel-gantt-table .mussel-gantt-row[aria-rowindex="${active.row + 2}"]`);
    }

    selectionPayload() {
        const s = this.selection;
        const links = [];
        for (const key of s.links) {
            links.push(...splitKey(key));
        }

        const tasks = [...s.tasks].filter(x => !s.excluded.has(x));
        return { tasks, links, active: s.active?.id ?? null, column: s.active?.col ?? null, rows: s.rows, from: s.from, to: s.to, excluded: [...s.excluded] };
    }

    setSelection(next) {
        this.selection = next;
        this.applySelection();
        this.drawOverlay();
        if (!this.selectionQueued) {
            this.selectionQueued = true;
            queueMicrotask(() => {
                this.selectionQueued = false;
                this.track(this.call('SelectAsync', this.selectionPayload()));
            });
        }
    }

    selectFromHost(tasks, links, active, column, rows) {
        const next = emptySelection();
        next.tasks = new Set(tasks ?? []);
        for (let i = 0; i + 1 < (links?.length ?? 0); i += 2) {
            next.links.add(linkKey(links[i], links[i + 1]));
        }

        const row = active ? this.rowIndexOf(active) : -1;
        next.active = active ? { id: active, col: column ?? this.selection.active?.col ?? this.firstDataColumn(), row } : this.selection.active;
        next.anchor = active ? { id: active, row, col: next.active.col } : null;
        next.rows = Boolean(rows);
        this.selection = next;
        this.applySelection();
        this.drawOverlay();
    }

    rowIndexOf(id) {
        const row = this.rowElement(id);
        if (row) {
            return Number(row.getAttribute('aria-rowindex')) - 2;
        }

        const bar = this.barElement(id);
        return bar ? Number(bar.dataset.row) : -1;
    }

    firstDataColumn() {
        return this.columns().find(x => x !== 'Number') ?? this.columns()[0] ?? null;
    }

    selectCell(id, row, col, e) {
        const s = this.selection;
        const next = emptySelection();
        if (e.shiftKey && s.anchor) {
            next.anchor = s.anchor;
            next.active = s.active ?? { id, row, col };
            next.from = s.anchor.row;
            next.to = row;
            next.cols = [s.anchor.col, col];
        } else {
            next.active = { id, row, col };
            next.anchor = { id, row, col };
            next.cols = [col, col];
            if (id) {
                next.tasks.add(id);
            }
        }

        this.setSelection(next);
    }

    selectTask(id, row, e, keepColumn) {
        const s = this.selection;
        const col = keepColumn ? (s.active?.col ?? this.firstDataColumn()) : this.firstDataColumn();
        const next = emptySelection();
        next.rows = true;
        if (e.shiftKey && s.anchor) {
            next.tasks = e.ctrlKey || e.metaKey ? new Set(s.tasks) : new Set();
            next.from = s.anchor.row;
            next.to = row;
            next.anchor = s.anchor;
            next.active = { id, row, col };
        } else if (e.ctrlKey || e.metaKey) {
            next.tasks = new Set(s.tasks);
            next.excluded = new Set(s.excluded);
            next.from = s.from;
            next.to = s.to;
            if (this.isSelected(id, row) && s.rows) {
                next.tasks.delete(id);
                if ((s.from >= 0) && (row >= Math.min(s.from, s.to)) && (row <= Math.max(s.from, s.to))) {
                    next.excluded.add(id);
                }
            } else {
                next.excluded.delete(id);
                next.tasks.add(id);
            }

            next.anchor = { id, row, col };
            next.active = { id, row, col };
        } else {
            next.tasks.add(id);
            next.anchor = { id, row, col };
            next.active = { id, row, col };
        }

        this.setSelection(next);
    }

    selectLink(predecessor, successor, e) {
        const s = this.selection;
        const next = emptySelection();
        next.active = s.active;
        next.anchor = s.anchor;
        const key = linkKey(predecessor, successor);
        if (e?.ctrlKey || e?.metaKey) {
            next.links = new Set(s.links);
            if (next.links.has(key)) {
                next.links.delete(key);
            } else {
                next.links.add(key);
            }
        } else {
            next.links.add(key);
        }

        this.setSelection(next);
    }

    clearLinks() {
        if (this.selection.links.size === 0) {
            return;
        }

        this.setSelection({ ...this.selection, links: new Set() });
    }

    collapseSelection() {
        const s = this.selection;
        if ((s.links.size === 0) && (s.from < 0) && (s.tasks.size <= 1) && (s.excluded.size === 0) && !s.rows) {
            return false;
        }

        const next = emptySelection();
        next.active = s.active;
        next.anchor = s.active ? { ...s.active } : null;
        next.cols = s.active ? [s.active.col, s.active.col] : null;
        if (s.active?.id) {
            next.tasks.add(s.active.id);
        }

        this.setSelection(next);
        return true;
    }

    drawOverlay() {
        const layers = this.layers;
        if (!layers?.handles) {
            return;
        }

        layers.links.replaceChildren();
        layers.handles.replaceChildren();
        for (const key of this.selection.links) {
            const [predecessor, successor] = splitKey(key);
            const path = this.linkPath(predecessor, successor);
            if (!path) {
                continue;
            }

            const copy = svg('path', 'mussel-gantt-link-selected');
            copy.setAttribute('d', path.getAttribute('d'));
            layers.links.append(copy);
            if ((this.selection.links.size === 1) && !this.state.readOnly) {
                const points = pathPoints(path.getAttribute('d') ?? '');
                for (const [point, id] of [[points[0], predecessor], [points[points.length - 1], successor]]) {
                    if (point && this.allowsId(id, Permission.dependencies)) {
                        const handle = svg('circle', 'mussel-gantt-link-handle');
                        handle.setAttribute('cx', point.x);
                        handle.setAttribute('cy', point.y);
                        handle.setAttribute('r', this.pointerType === 'touch' ? 7 : 4);
                        layers.handles.append(handle);
                    }
                }

                if (this.pointerType === 'touch') {
                    const last = points[points.length - 1];
                    const remove = svg('g', 'mussel-gantt-link-remove');
                    remove.setAttribute('transform', `translate(${last.x - 14},${last.y - 14})`);
                    remove.append(svg('circle'), svg('path'));
                    remove.lastChild.setAttribute('d', 'M-4 -4L4 4M4 -4L-4 4');
                    remove.firstChild.setAttribute('r', 9);
                    layers.handles.append(remove);
                }
            }
        }

        if (this.state.readOnly || this.drag) {
            return;
        }

        const shown = new Set();
        const draw = bar => {
            if (!bar || shown.has(bar.dataset.id)) {
                return;
            }

            shown.add(bar.dataset.id);
            this.drawHandles(this.taskOf(bar));
        };
        if (this.pointerType !== 'touch') {
            draw(this.hovered ? this.barElement(this.hovered) : null);
        }

        for (const bar of this.root.querySelectorAll(`.mussel-gantt-chart .mussel-gantt-task.${Selected}`)) {
            if (shown.size >= 20) {
                break;
            }

            draw(bar);
        }
    }

    drawHandles(task) {
        const g = this.geometry(task);
        const layer = this.layers.handles;
        const touch = this.pointerType === 'touch';
        if (!task.group && !task.milestone && this.allows(task, Permission.progress)) {
            const x = this.doneX(task, g);
            const size = touch ? 7 : 4;
            const knob = svg('path', 'mussel-gantt-progress-knob');
            knob.setAttribute('d', `M${x} ${g.bottom - size}L${x + size} ${g.bottom + size}L${x - size} ${g.bottom + size}Z`);
            layer.append(knob);
        }

        if (this.state.dependencies && this.allows(task, Permission.dependencies)) {
            for (const x of [g.left - ConnectorGap, g.right + ConnectorGap]) {
                const connector = svg('circle', 'mussel-gantt-connector');
                connector.setAttribute('cx', x);
                connector.setAttribute('cy', g.middle);
                connector.setAttribute('r', touch ? 7 : 4);
                layer.append(connector);
            }
        }
    }

    hover(e) {
        if (e.pointerType === 'touch') {
            return;
        }

        this.pointerType = e.pointerType || 'mouse';
        if (this.linking) {
            this.moveLinking(e);
            return;
        }

        if (this.press || this.drag || !e.target.closest?.('.mussel-gantt-body')) {
            if (!this.press && !this.drag) {
                this.setHovered(null);
                this.setCursor('');
            }

            return;
        }

        this.lastHover = e;
        if (!this.hoverFrame) {
            this.hoverFrame = requestAnimationFrame(() => {
                this.hoverFrame = 0;
                const event = this.lastHover;
                if (!event || !this.part('body')) {
                    return;
                }

                const hit = this.hitTest(this.point(event), false);
                this.setHovered(hit.kind === 'bar' ? hit.task.id : null);
                this.setCursor(this.cursorOf(hit));
            });
        }
    }

    cursorOf(hit) {
        if (hit.kind === 'bar') {
            switch (hit.zone) {
                case 'start':
                case 'finish':
                    return 'resize';
                case 'progress':
                    return 'progress';
                case 'move':
                    return 'move';
                case 'link-start':
                case 'link-finish':
                    return 'link';
                default:
                    return 'pointer';
            }
        }

        if ((hit.kind === 'link') || (hit.kind === 'remove')) {
            return 'pointer';
        }

        if (hit.kind === 'reconnect') {
            return 'link';
        }

        return hit.kind === 'empty' ? 'add' : '';
    }

    setCursor(value) {
        const body = this.part('body');
        if (!body) {
            return;
        }

        if (value) {
            body.dataset.cursor = value;
        } else {
            delete body.dataset.cursor;
        }
    }

    setHovered(id) {
        if (this.hovered === id) {
            return;
        }

        this.hovered = id;
        this.drawOverlay();
    }

    cellTitle(e) {
        const cell = e.target.closest?.('.mussel-gantt-cell');
        if (!cell || cell.classList.contains('mussel-gantt-issue')) {
            return;
        }

        const text = cell.querySelector('.mussel-gantt-text') ?? cell;
        if (text.scrollWidth > text.clientWidth + 1) {
            cell.setAttribute('title', cell.textContent.trim());
        } else {
            cell.removeAttribute('title');
        }
    }

    outsideDown(e) {
        if (this.menu && !this.menu.element.contains(e.target)) {
            this.closeMenu();
        }
    }

    down(e) {
        this.pointerType = e.pointerType || 'mouse';
        if (e.target.closest('.mussel-gantt-float')) {
            return;
        }

        if (e.pointerType === 'touch') {
            this.touchDown(e);
            return;
        }

        if (e.button !== 0) {
            return;
        }

        if (e.target.closest('.mussel-gantt-splitter')) {
            this.dragSplitter(e);
            return;
        }

        const handle = e.target.closest('[data-resize]');
        if (handle) {
            this.dragColumn(e, handle);
            return;
        }

        this.hideReason();
        if (e.target.closest('[data-toggle]')) {
            return;
        }

        const cell = e.target.closest('.mussel-gantt-table .mussel-gantt-cell');
        if (cell) {
            this.focus();
            this.cellDown(cell, e);
            return;
        }

        if (e.target.closest('.mussel-gantt-body')) {
            this.focus();
            e.preventDefault();
            this.bodyDown(e, false);
        }
    }

    focus() {
        if (!this.root.contains(document.activeElement) || (document.activeElement === document.body)) {
            this.root.focus({ preventScroll: true });
        }
    }

    cellDown(cell, e) {
        const row = cell.closest('.mussel-gantt-row');
        const index = Number(row.getAttribute('aria-rowindex')) - 2;
        const id = row.dataset.id ?? null;
        if (cell.classList.contains('mussel-gantt-number')) {
            if (id) {
                this.selectTask(id, index, e, true);
            }

            return;
        }

        this.selectCell(id, index, cell.dataset.col, e);
    }

    bodyDown(e, touch) {
        const p = this.point(e);
        if (this.linking) {
            this.linkingClick(p, e, touch);
            return;
        }

        const hit = this.hitTest(p, touch);
        this.press = {
            pointerId: e.pointerId,
            start: p,
            client: { x: e.clientX, y: e.clientY },
            hit,
            touch,
            armed: !touch,
            moved: false,
            scroll: { left: this.scroller.scrollLeft, top: this.scroller.scrollTop },
            shift: this.shift,
            version: this.data().version,
            event: e
        };
        const target = this.scroller;
        try {
            target.setPointerCapture(e.pointerId);
        } catch {
        }

        const move = ev => {
            if (ev.pointerId === e.pointerId) {
                this.pressMove(ev);
            }
        };
        const up = ev => {
            if (ev.pointerId !== e.pointerId) {
                return;
            }

            cleanup();
            this.pressUp(ev, ev.type === 'pointerup');
        };
        const cleanup = () => {
            target.removeEventListener('pointermove', move);
            target.removeEventListener('pointerup', up);
            target.removeEventListener('pointercancel', up);
            target.removeEventListener('lostpointercapture', up);
            if (target.hasPointerCapture?.(e.pointerId)) {
                target.releasePointerCapture(e.pointerId);
            }
        };
        this.press.cleanup = cleanup;
        target.addEventListener('pointermove', move);
        target.addEventListener('pointerup', up);
        target.addEventListener('pointercancel', up);
        target.addEventListener('lostpointercapture', up);
        if (touch) {
            this.press.timer = setTimeout(() => this.longPress(), LongPress);
        }
    }

    pressMove(e) {
        const press = this.press;
        if (!press) {
            return;
        }

        this.pointer = { x: e.clientX, y: e.clientY, alt: e.altKey };
        const dx = e.clientX - press.client.x;
        const dy = e.clientY - press.client.y;
        if (this.drag) {
            this.moveDrag(e);
            return;
        }

        if (press.panning) {
            this.pan(press, dx, dy);
            return;
        }

        const distance = Math.hypot(dx, dy);
        if (press.touch && !press.armed) {
            if (distance > TouchSlop) {
                clearTimeout(press.timer);
                press.panning = true;
                press.moved = true;
                this.pan(press, dx, dy);
            }

            return;
        }

        if (distance <= (press.touch ? TouchSlop : DragThreshold)) {
            return;
        }

        press.moved = true;
        if (!this.beginDrag(press, e)) {
            press.panning = true;
            this.pan(press, dx, dy);
        }
    }

    pan(press, dx, dy) {
        if (press.overTable) {
            this.setShift(press.shift - dx);
            this.scroller.scrollTop = press.scroll.top - dy;
            return;
        }

        this.scroller.scrollLeft = press.scroll.left - dx;
        this.scroller.scrollTop = press.scroll.top - dy;
    }

    longPress() {
        const press = this.press;
        if (!press || press.moved) {
            return;
        }

        press.armed = true;
        press.hit = this.hitTest(press.start, true);
        this.root.classList.add('mussel-gantt-armed');
    }

    pressUp(e, done) {
        const press = this.press;
        this.press = null;
        clearTimeout(press?.timer);
        this.root.classList.remove('mussel-gantt-armed');
        this.stopEdge();
        if (!press) {
            return;
        }

        if (this.drag) {
            if (done) {
                this.endDrag(e);
            } else {
                this.cancelDrag();
            }

            return;
        }

        if (!press.moved && done) {
            this.tap(press, e);
        }
    }

    tap(press, e) {
        const hit = press.hit;
        switch (hit.kind) {
            case 'bar':
                if (((hit.zone === 'link-start') || (hit.zone === 'link-finish')) && this.editable()) {
                    this.startLinking(hit.task, hit.zone === 'link-start' ? 'start' : 'finish', press.start);
                    return;
                }

                this.selectTask(hit.task.id, hit.task.row, e, true);
                this.pointerEvent(false, ElementKind.bar, hit.task.id, null, null, press.start, e);
                return;
            case 'link':
            case 'reconnect':
                this.selectLink(hit.predecessor, hit.successor, e);
                this.pointerEvent(false, ElementKind.dependency, null, hit.predecessor, hit.successor, press.start, e);
                return;
            case 'remove':
                this.runCommand(this.command('Delete'));
                return;
            default:
                this.clearLinks();
                this.pointerEvent(false, hit.kind === 'empty' ? ElementKind.row : ElementKind.background, null, null, null, press.start, e);
        }
    }

    pointerEvent(doubleClick, kind, taskId, predecessor, successor, p, e) {
        if (!this.state.clicks) {
            return;
        }

        const d = this.data();
        const day = p ? Math.floor(d.origin + (p.x / d.dayWidth)) : null;
        this.call('PointerAsync', doubleClick, kind, taskId, predecessor, successor, day, e.shiftKey, e.ctrlKey, e.altKey, e.metaKey);
    }

    beginDrag(press, e) {
        const hit = press.hit;
        if (!this.editable()) {
            return false;
        }

        if (hit.kind === 'bar') {
            switch (hit.zone) {
                case 'move':
                case 'start':
                case 'finish':
                case 'progress':
                    this.beginBarDrag(hit.task, hit.zone, press, e);
                    return true;
                case 'link-start':
                case 'link-finish':
                    this.beginConnect(hit.task, hit.zone === 'link-start' ? 'start' : 'finish', press, null);
                    return true;
                default:
                    return false;
            }
        }

        if (hit.kind === 'reconnect') {
            this.beginReconnect(hit, press);
            return true;
        }

        if (hit.kind === 'empty') {
            this.beginNewTask(hit.row, press, e);
            return true;
        }

        return false;
    }

    tag(text, x, y, bad) {
        let tag = this.drag?.tag;
        if (!tag) {
            tag = html('div', 'mussel-gantt-tag');
            this.float().append(tag);
            if (this.drag) {
                this.drag.tag = tag;
            }
        }

        tag.textContent = text;
        tag.classList.toggle('mussel-gantt-tag-bad', Boolean(bad));
        const client = this.clientOf(x, y);
        tag.style.left = `${Math.round(client.x)}px`;
        tag.style.top = `${Math.round(client.y)}px`;
        return tag;
    }

    float() {
        return this.part('float') ?? this.root;
    }

    dateText(day) {
        return formatDate(day, this.texts);
    }

    rangeText(start, finish, milestone) {
        if (milestone || (start === finish)) {
            return this.dateText(start);
        }

        const duration = this.calendar.count(start, finish);
        return `${this.dateText(start)} – ${this.dateText(finish)}  ${duration}${this.texts.workingDayUnit ?? ''}`;
    }

    ghostOf(task) {
        const original = task.element;
        const ghost = original.cloneNode(true);
        ghost.querySelector('title')?.remove();
        ghost.querySelector('.mussel-gantt-label')?.remove();
        ghost.classList.add('mussel-gantt-ghost');
        ghost.classList.remove(Selected);
        this.layers.ghosts.append(ghost);
        original.classList.add('mussel-gantt-dragging');
        return ghost;
    }

    shapeGhost(ghost, task, start, finish, progress) {
        const d = this.data();
        const rowY = task.row * d.rowHeight;
        if (task.milestone || task.dot || task.group) {
            ghost.setAttribute('transform', `translate(${(start - task.start) * d.dayWidth},${rowY})`);
            return;
        }

        const left = (start - d.origin) * d.dayWidth;
        const right = (finish + 1 - d.origin) * d.dayWidth;
        const shaped = { ...task, start, finish };
        const done = (donePosition(this.calendar, shaped, progress) - d.origin) * d.dayWidth;
        for (const rect of ghost.querySelectorAll('.mussel-gantt-rest, .mussel-gantt-frame')) {
            rect.setAttribute('x', left);
            rect.setAttribute('width', Math.max(0, right - left));
        }

        let doneRect = ghost.querySelector('.mussel-gantt-done');
        if (!doneRect && (progress > 0)) {
            doneRect = svg('rect', 'mussel-gantt-done');
            ghost.querySelector('.mussel-gantt-rest')?.after(doneRect);
        }

        if (doneRect) {
            doneRect.setAttribute('x', left);
            doneRect.setAttribute('width', Math.max(0, done - left));
        }
    }

    beginBarDrag(task, zone, press, e) {
        this.setHovered(null);
        const ghost = this.ghostOf(task);
        this.drag = { kind: 'bar', zone, task, ghost, press, start: task.start, finish: task.finish, progress: task.progress, moved: false };
        this.root.classList.add('mussel-gantt-dragging-root');
        this.drawOverlay();
        this.moveDrag(e);
    }

    moveDrag(e) {
        const drag = this.drag;
        if (!drag) {
            return;
        }

        this.pointer = { x: e.clientX, y: e.clientY, alt: e.altKey };
        drag.alt = e.altKey;
        drag.moved = true;
        const p = this.point(e);
        switch (drag.kind) {
            case 'bar':
                this.moveBar(drag, p, e.altKey);
                this.edge(e, false);
                break;
            case 'new':
                this.moveNewTask(drag, p, e.altKey);
                this.edge(e, false);
                break;
            case 'connect':
            case 'reconnect':
                this.moveConnect(drag, p);
                this.edge(e, true);
                break;
            default:
                break;
        }
    }

    moveBar(drag, p, alt) {
        const d = this.data();
        const task = drag.task;
        const dx = p.x - drag.press.start.x;
        const days = dx / d.dayWidth;
        let result;
        if (drag.zone === 'progress') {
            const g = this.geometry(task);
            const progress = task.dot
                ? Math.max(0, Math.min(100, Math.round((p.x - g.left) * 100 / Math.max(1, g.right - g.left))))
                : progressAt(this.calendar, task, d.origin + (p.x / d.dayWidth));
            drag.progress = progress;
            this.shapeGhost(drag.ghost, task, task.start, task.finish, progress);
            const g2 = this.geometry(task);
            this.tag(`${progress}%`, this.doneX({ ...task, progress }, g2), g2.top, false);
            return;
        }

        if (drag.zone === 'move') {
            const delta = d.dayWidth < CoarseDayWidth ? Math.round(days / 7) * 7 : Math.round(days);
            result = moveDates(this.calendar, task, delta, alt);
        } else {
            const delta = d.dayWidth < CoarseDayWidth ? Math.round(days / 7) * 7 : Math.round(days);
            result = drag.zone === 'start' ? startDates(this.calendar, task, task.start + delta, alt) : finishDates(this.calendar, task, task.finish + delta, alt);
        }

        drag.start = result.start;
        drag.finish = result.finish;
        this.shapeGhost(drag.ghost, task, result.start, result.finish, task.progress);
        const g = this.geometry({ ...task, start: result.start, finish: result.finish });
        this.tag(this.rangeText(result.start, result.finish, task.milestone), g.left, g.top, false);
    }

    endDrag(e) {
        const drag = this.drag;
        if (!drag) {
            return;
        }

        this.stopEdge();
        if (drag.kind === 'bar') {
            this.endBar(drag, e);
        } else if (drag.kind === 'new') {
            this.endNewTask(drag, e);
        } else {
            this.endConnect(drag, e);
        }
    }

    finishDrag() {
        const drag = this.drag;
        this.drag = null;
        this.root.classList.remove('mussel-gantt-dragging-root');
        drag?.tag?.remove();
        this.layers?.targets?.replaceChildren();
        this.layers?.temp?.replaceChildren();
        this.drawOverlay();
        return drag;
    }

    cancelDrag() {
        const drag = this.drag;
        if (!drag) {
            if (this.press) {
                this.press.cleanup?.();
                clearTimeout(this.press.timer);
                this.press = null;
            }

            return;
        }

        this.press?.cleanup?.();
        this.press = null;
        this.stopEdge();
        drag.ghost?.remove();
        drag.task?.element?.classList.remove('mussel-gantt-dragging');
        drag.path?.classList.remove('mussel-gantt-reconnecting');
        this.finishDrag();
    }

    endBar(drag, e) {
        const task = drag.task;
        this.finishDrag();
        const changed = drag.zone === 'progress' ? drag.progress !== task.progress : (drag.start !== task.start) || (drag.finish !== task.finish);
        if (!changed) {
            drag.ghost.remove();
            task.element.classList.remove('mussel-gantt-dragging');
            return;
        }

        const value = drag.zone === 'progress' ? drag.progress : drag.zone === 'finish' ? drag.finish : drag.start;
        const entry = this.entry([drag.ghost], [task.element], { x: e.clientX, y: e.clientY });
        this.commit(entry, () => this.dotnet.invokeMethodAsync('CommitTaskAsync', drag.zone, task.id, value, Boolean(drag.alt), drag.press.version, this.rejections, this.selectionPayload()));
    }

    beginNewTask(row, press, e) {
        const d = this.data();
        const day = Math.floor(d.origin + (press.start.x / d.dayWidth));
        const ghost = svg('g', 'mussel-gantt-task mussel-gantt-ghost');
        ghost.setAttribute('transform', `translate(0,${row * d.rowHeight})`);
        ghost.append(svg('rect', 'mussel-gantt-rest'));
        this.layers.ghosts.append(ghost);
        this.drag = { kind: 'new', row, day, start: day, finish: day, ghost, press };
        this.root.classList.add('mussel-gantt-dragging-root');
        this.moveDrag(e);
    }

    moveNewTask(drag, p, alt) {
        const d = this.data();
        const day = Math.floor(d.origin + (p.x / d.dayWidth));
        let start = Math.min(drag.day, day);
        let finish = Math.max(drag.day, day);
        if (!alt) {
            start = this.calendar.next(start);
            finish = this.calendar.previous(finish);
            if (finish < start) {
                finish = start;
            }
        }

        drag.start = start;
        drag.finish = finish;
        const rect = drag.ghost.firstChild;
        const left = (start - d.origin) * d.dayWidth;
        rect.setAttribute('x', left);
        rect.setAttribute('width', (finish + 1 - start) * d.dayWidth);
        this.tag(this.rangeText(start, finish, false), left, (drag.row * d.rowHeight) + (d.rowHeight * (1 - BarRatio) / 2), false);
    }

    endNewTask(drag, e) {
        this.finishDrag();
        const entry = this.entry([drag.ghost], [], { x: e.clientX, y: e.clientY });
        this.commit(entry, () => this.dotnet.invokeMethodAsync('CommitAddTaskAsync', drag.start, drag.finish, Boolean(drag.alt), this.rejections, this.selectionPayload()));
    }

    loadTargets(fixedId, fixedIsPredecessor, replacing) {
        const holder = { value: null };
        this.dotnet.invokeMethodAsync('Unconnectable', fixedId, fixedIsPredecessor, replacing?.[0] ?? null, replacing?.[1] ?? null)
            .then(value => {
                holder.value = value;
                const drag = this.drag ?? this.linking;
                if ((drag?.targets === holder) && drag.point) {
                    this.moveConnect(drag, drag.point);
                }
            })
            .catch(() => { });
        return holder;
    }

    beginConnect(task, end, press, linking) {
        this.setHovered(null);
        const g = this.geometry(task);
        const from = { x: end === 'start' ? g.left - ConnectorGap : g.right + ConnectorGap, y: g.middle };
        this.drag = {
            kind: 'connect',
            fixed: task,
            fixedEnd: end,
            fixedIsPredecessor: true,
            from,
            press,
            linking,
            targets: this.loadTargets(task.id, true, null),
            version: this.data().version,
            target: null
        };
        this.root.classList.add('mussel-gantt-dragging-root');
        this.drawOverlay();
        if (press) {
            this.moveConnect(this.drag, press.start);
        }
    }

    beginReconnect(hit, press) {
        const ends = typeEnds(hit.type);
        const fixedId = hit.moving === 'predecessor' ? hit.successor : hit.predecessor;
        const fixedEnd = hit.moving === 'predecessor' ? ends.to : ends.from;
        const bar = this.barElement(fixedId);
        const path = this.linkPath(hit.predecessor, hit.successor);
        const points = pathPoints(path?.getAttribute('d') ?? '');
        const from = hit.moving === 'predecessor' ? points[points.length - 1] : points[0];
        path?.classList.add('mussel-gantt-reconnecting');
        this.drag = {
            kind: 'reconnect',
            fixed: bar ? this.taskOf(bar) : { id: fixedId, group: false, permissions: Permission.all },
            fixedEnd,
            fixedIsPredecessor: hit.moving === 'successor',
            key: [hit.predecessor, hit.successor],
            type: hit.type,
            path,
            from: from ?? press.start,
            press,
            targets: this.loadTargets(fixedId, hit.moving === 'successor', [hit.predecessor, hit.successor]),
            version: this.data().version,
            target: null
        };
        this.root.classList.add('mussel-gantt-dragging-root');
        this.drawOverlay();
        this.moveConnect(this.drag, press.start);
    }

    connectTarget(drag, p) {
        const bar = this.barAtRow(this.rowAt(p.y));
        if (!bar) {
            return null;
        }

        const task = this.taskOf(bar);
        const g = this.geometry(task);
        if ((p.x < g.left - 4) || (p.x > g.right + 4)) {
            return null;
        }

        const end = p.x < (g.left + g.right) / 2 ? 'start' : 'finish';
        const type = drag.fixedIsPredecessor ? linkType(drag.fixedEnd, end) : linkType(end, drag.fixedEnd);
        const successorIsGroup = drag.fixedIsPredecessor ? task.group : drag.fixed.group;
        let reason = connectReason(drag.targets.value, task.id, type, successorIsGroup, task.permissions, this.texts);
        if ((reason === null) && drag.key && (task.id === (drag.fixedIsPredecessor ? drag.key[1] : drag.key[0])) && (type === drag.type)) {
            reason = '';
        }

        return { task, end, type, g, reason };
    }

    moveConnect(drag, p) {
        drag.point = p;
        const target = this.connectTarget(drag, p);
        drag.target = target;
        const temp = this.layers.temp;
        temp.replaceChildren();
        this.layers.targets.replaceChildren();
        const end = target ? { x: target.end === 'start' ? target.g.left : target.g.right, y: target.g.middle } : p;
        const line = svg('path', 'mussel-gantt-link-temp');
        line.setAttribute('d', `M${drag.from.x} ${drag.from.y}L${end.x} ${end.y}`);
        temp.append(line);
        if (target) {
            const half = svg('rect', target.reason === null ? 'mussel-gantt-target' : 'mussel-gantt-target mussel-gantt-target-bad');
            const middle = (target.g.left + target.g.right) / 2;
            half.setAttribute('x', target.end === 'start' ? target.g.left : middle);
            half.setAttribute('y', target.g.top);
            half.setAttribute('width', Math.max(1, (target.g.right - target.g.left) / 2));
            half.setAttribute('height', Math.max(1, target.g.bottom - target.g.top));
            this.layers.targets.append(half);
        }

        const fixedName = this.taskName(drag.fixed.id);
        const targetName = target ? this.taskName(target.task.id) : '';
        const typeName = target ? LinkTypeNames[target.type] : '';
        const names = drag.fixedIsPredecessor ? [fixedName, targetName] : [targetName, fixedName];
        const text = target?.reason ? target.reason : target ? `${names[0]} → ${names[1]} (${typeName})` : fixedName;
        this.tag(text, p.x + 12, p.y + 12, Boolean(target?.reason));
    }

    taskName(id) {
        const row = this.rowElement(id);
        const name = row?.querySelector('.mussel-gantt-name .mussel-gantt-text')?.textContent ?? '';
        const number = row?.querySelector('.mussel-gantt-number')?.textContent ?? '';
        return `${number} ${name}`.trim();
    }

    endConnect(drag, e) {
        const target = drag.target;
        this.finishDrag();
        drag.path?.classList.remove('mussel-gantt-reconnecting');
        if (!target) {
            return;
        }

        if (target.reason) {
            this.showReason(target.reason, { x: e.clientX, y: e.clientY });
            return;
        }

        if (target.reason === '') {
            return;
        }

        const temp = svg('path', 'mussel-gantt-link-temp mussel-gantt-ghost');
        temp.setAttribute('d', `M${drag.from.x} ${drag.from.y}L${target.end === 'start' ? target.g.left : target.g.right} ${target.g.middle}`);
        this.layers.ghosts.append(temp);
        const hidden = drag.path ? [drag.path] : [];
        const entry = this.entry([temp], hidden, { x: e.clientX, y: e.clientY });
        if (drag.kind === 'connect') {
            this.commit(entry, () => this.dotnet.invokeMethodAsync('CommitConnectAsync', drag.fixed.id, target.task.id, target.type, drag.version, this.rejections, this.selectionPayload()));
            return;
        }

        this.commit(entry, () => this.dotnet.invokeMethodAsync(
            'CommitReconnectAsync', drag.key[0], drag.key[1], !drag.fixedIsPredecessor, target.task.id, target.type, drag.version, this.rejections, this.selectionPayload()));
    }

    startLinking(task, end, p) {
        this.beginConnect(task, end, null, true);
        this.linking = this.drag;
        this.drag = null;
        this.root.classList.remove('mussel-gantt-dragging-root');
        this.root.classList.add('mussel-gantt-linking');
        this.moveConnect(this.linking, p);
    }

    moveLinking(e) {
        if (!this.part('body')) {
            return;
        }

        this.moveConnect(this.linking, this.point(e));
    }

    linkingClick(p, e, touch) {
        const linking = this.linking;
        const target = this.connectTarget(linking, p);
        if (!target) {
            this.cancelLinking();
            return;
        }

        linking.target = target;
        this.linking = null;
        this.root.classList.remove('mussel-gantt-linking');
        this.drag = linking;
        this.endConnect(linking, e);
        if (touch) {
            this.drawOverlay();
        }
    }

    cancelLinking() {
        if (!this.linking) {
            return false;
        }

        this.linking.tag?.remove();
        this.linking = null;
        this.root.classList.remove('mussel-gantt-linking');
        this.layers?.temp?.replaceChildren();
        this.layers?.targets?.replaceChildren();
        this.drawOverlay();
        return true;
    }

    edge(e, vertical) {
        const touch = this.press?.touch;
        if (touch && !this.press?.moved) {
            return;
        }

        const rect = this.scroller.getBoundingClientRect();
        const left = rect.left + this.tableWidth();
        const right = rect.left + this.scroller.clientWidth;
        const top = rect.top + (this.data().rowHeight * 2);
        const bottom = rect.top + this.scroller.clientHeight;
        const dx = edgeScroll(e.clientX, left, right);
        const dy = vertical ? edgeScroll(e.clientY, top, bottom) : 0;
        if ((dx === 0) && (dy === 0)) {
            this.stopEdge();
            return;
        }

        this.edgeStep = { dx, dy };
        if (!this.edgeFrame) {
            const tick = () => {
                if (!this.drag || !this.edgeStep) {
                    this.edgeFrame = 0;
                    return;
                }

                this.scroller.scrollLeft += this.edgeStep.dx;
                this.scroller.scrollTop += this.edgeStep.dy;
                if (this.pointer) {
                    this.moveDrag({ clientX: this.pointer.x, clientY: this.pointer.y, altKey: this.pointer.alt });
                }

                this.edgeFrame = requestAnimationFrame(tick);
            };
            this.edgeFrame = requestAnimationFrame(tick);
        }
    }

    stopEdge() {
        this.edgeStep = null;
        cancelAnimationFrame(this.edgeFrame);
        this.edgeFrame = 0;
    }

    entry(ghosts, hidden, point) {
        return { ghosts, hidden, point, version: null };
    }

    commit(entry, call) {
        this.pending.push(entry);
        if (this.state.wait) {
            this.waiting = true;
            for (const ghost of entry.ghosts) {
                ghost.setAttribute('data-pending', '');
            }
        }

        const run = this.commits.then(() => this.send(entry, call));
        this.commits = run;
        this.track(run);
    }

    async send(entry, call) {
        if (!this.pending.includes(entry)) {
            return;
        }

        let result = null;
        try {
            result = await this.answered(call());
        } catch {
            result = null;
            this.rejections = AllRejections;
        }

        this.waiting = false;
        for (const ghost of entry.ghosts) {
            ghost.removeAttribute('data-pending');
        }

        if (result) {
            this.rejections = result.rejections;
        }

        if (result?.accepted) {
            entry.version = result.version;
            this.settlePending();
            return;
        }

        this.revertFrom(entry);
        if (result?.reason) {
            this.showReason(result.reason, entry.point);
        }
    }

    cleanEntry(entry) {
        for (const ghost of entry.ghosts) {
            ghost.remove();
        }

        for (const element of entry.hidden) {
            element.classList.remove('mussel-gantt-dragging');
        }
    }

    settlePending() {
        const rendered = this.data().version;
        const kept = [];
        for (const entry of this.pending) {
            if ((entry.version === null) || (rendered < entry.version)) {
                kept.push(entry);
            } else {
                this.cleanEntry(entry);
            }
        }

        this.pending = kept;
        for (const entry of kept) {
            for (const element of entry.hidden) {
                if (element.isConnected) {
                    element.classList.add('mussel-gantt-dragging');
                }
            }
        }
    }

    revertFrom(entry) {
        const index = this.pending.indexOf(entry);
        if (index < 0) {
            return;
        }

        for (const item of this.pending.splice(index)) {
            this.cleanEntry(item);
        }

        this.settlePending();
    }

    showReason(text, point) {
        this.hideReason();
        if (!text) {
            return;
        }

        const reason = html('div', 'mussel-gantt-reason', text);
        reason.setAttribute('role', 'status');
        const at = point ?? this.reasonPoint();
        reason.style.left = `${Math.round(at.x)}px`;
        reason.style.top = `${Math.round(at.y)}px`;
        this.float().append(reason);
        this.reason = { element: reason, timer: setTimeout(() => this.hideReason(), ReasonDuration) };
    }

    reasonPoint() {
        const cell = this.root.querySelector('.mussel-gantt-active') ?? this.root.querySelector(`.mussel-gantt-chart .mussel-gantt-task.${Selected}`);
        if (cell) {
            const rect = cell.getBoundingClientRect();
            return { x: rect.left, y: rect.bottom + 4 };
        }

        const rect = this.root.getBoundingClientRect();
        return { x: rect.left + (rect.width / 2), y: rect.top + (rect.height / 2) };
    }

    hideReason() {
        if (!this.reason) {
            return;
        }

        clearTimeout(this.reason.timer);
        this.reason.element.remove();
        this.reason = null;
    }

    click(e) {
        const toggle = e.target.closest('[data-toggle]');
        if (toggle) {
            e.preventDefault();
            this.call('ToggleAsync', toggle.dataset.toggle);
            return;
        }

        const row = e.target.closest('.mussel-gantt-table .mussel-gantt-row');
        if (row && this.state.clicks && (e.detail <= 1)) {
            this.call('PointerAsync', false, ElementKind.row, row.dataset.id ?? null, null, null, null, e.shiftKey, e.ctrlKey, e.altKey, e.metaKey);
        }
    }

    doubleClick(e) {
        const target = document.elementFromPoint(e.clientX, e.clientY) ?? e.target;
        if (!this.root.contains(target) || target.closest('.mussel-gantt-float')) {
            return;
        }

        const row = target.closest('.mussel-gantt-table .mussel-gantt-row');
        if (row) {
            if (this.state.clicks) {
                this.call('PointerAsync', true, ElementKind.row, row.dataset.id ?? null, null, null, null, e.shiftKey, e.ctrlKey, e.altKey, e.metaKey);
            }

            return;
        }

        if (!target.closest('.mussel-gantt-body')) {
            return;
        }

        const p = this.point(e);
        const hit = this.hitTest(p, this.pointerType === 'touch');
        if (hit.kind === 'bar') {
            this.pointerEvent(true, ElementKind.bar, hit.task.id, null, null, p, e);
            this.runCommand(this.command('TaskInformation'), null, true);
            return;
        }

        if ((hit.kind === 'link') || (hit.kind === 'reconnect')) {
            this.pointerEvent(true, ElementKind.dependency, null, hit.predecessor, hit.successor, p, e);
            this.selectLink(hit.predecessor, hit.successor, null);
            this.runCommand(this.command('EditDependency'), null, true);
            return;
        }

        this.pointerEvent(true, hit.kind === 'empty' ? ElementKind.row : ElementKind.background, null, null, null, p, e);
    }

    focusOut(e) {
        if (e.relatedTarget && this.root.contains(e.relatedTarget)) {
            return;
        }

        this.cancelDrag();
        this.cancelLinking();
    }

    keyDown(e) {
        if (this.dialog?.element.contains(e.target)) {
            return;
        }

        if (this.menu) {
            if (this.menuKey(e)) {
                e.preventDefault();
            }

            return;
        }

        if (this.drag || this.press?.moved) {
            if (e.key === 'Escape') {
                e.preventDefault();
                this.cancelDrag();
            } else if (!['Shift', 'Control', 'Alt', 'Meta'].includes(e.key)) {
                e.preventDefault();
            }

            return;
        }

        if (e.isComposing || (e.keyCode === 229)) {
            return;
        }

        const typing = e.target?.closest?.(InputSelector) && (e.target !== this.root);
        if (typing) {
            return;
        }

        const name = keyName(e, this.mac);
        if (!name) {
            return;
        }

        if (name === 'Escape') {
            if (this.cancelLinking() || this.collapseSelection()) {
                e.preventDefault();
            }

            this.hideReason();
            return;
        }

        if ((name === 'ContextMenu') || (name === 'Shift+F10')) {
            e.preventDefault();
            this.keyMenu();
            return;
        }

        if (name === 'Shift+Space') {
            const active = this.selection.active;
            if (active?.id) {
                e.preventDefault();
                this.selectTask(active.id, active.row, {}, true);
            }

            return;
        }

        const command = this.commandMap.get(commandKey(name));
        if (!command || (command.name === 'Paste')) {
            return;
        }

        if ((name === 'Delete') && !this.selection.rows && (this.selection.links.size === 0)) {
            return;
        }

        if (!command.enabled && (this.inFlight.size === 0)) {
            return;
        }

        e.preventDefault();
        if (this.waiting && !command.local) {
            return;
        }

        this.runCommand(command, null, true);
    }

    runCommand(command, argument, force) {
        if (!command || (!command.enabled && !force)) {
            return;
        }

        if (command.local) {
            this.zoomCommand(command.name);
            return;
        }

        const selection = this.selectionPayload();
        const run = this.chain.then(async () => {
            await this.idle();
            await this.answered(this.dotnet.invokeMethodAsync('ExecuteCommandAsync', command.name, argument ?? null, selection));
        }).catch(() => { });
        this.chain = run;
    }

    paste(e) {
        if (!this.root.contains(document.activeElement) || e.target?.closest?.(InputSelector)) {
            return;
        }

        const text = e.clipboardData?.getData('text/plain') ?? '';
        if ((this.copiedText !== null) && sameText(text, this.copiedText)) {
            e.preventDefault();
            this.runCommand(this.command('Paste'));
        }
    }

    writeClipboard(text) {
        this.copiedText = text;
        navigator.clipboard?.writeText(text).catch(() => { });
    }

    contextMenu(e) {
        if (e.target.closest('.mussel-gantt-float')) {
            return;
        }

        e.preventDefault();
        if (this.pointerType === 'touch') {
            return;
        }

        const head = e.target.closest('.mussel-gantt-colhead');
        if (head) {
            this.openMenu('column', head.dataset.col, e.clientX, e.clientY);
            return;
        }

        const cell = e.target.closest('.mussel-gantt-table .mussel-gantt-cell');
        if (cell) {
            const row = cell.closest('.mussel-gantt-row');
            const index = Number(row.getAttribute('aria-rowindex')) - 2;
            const id = row.dataset.id ?? null;
            if (!this.cellSelected(index, cell.dataset.col, id)) {
                this.cellDown(cell, {});
            }

            this.openMenu(cell.classList.contains('mussel-gantt-number') ? 'task' : 'cell', cell.dataset.col, e.clientX, e.clientY);
            return;
        }

        if (e.target.closest('.mussel-gantt-body')) {
            const hit = this.hitTest(this.point(e), false);
            if (hit.kind === 'bar') {
                if (!this.isSelected(hit.task.id, hit.task.row)) {
                    this.selectTask(hit.task.id, hit.task.row, {}, true);
                }

                this.openMenu('task', null, e.clientX, e.clientY);
                return;
            }

            if ((hit.kind === 'link') || (hit.kind === 'reconnect')) {
                if (!this.selection.links.has(linkKey(hit.predecessor, hit.successor))) {
                    this.selectLink(hit.predecessor, hit.successor, null);
                }

                this.openMenu('dependency', null, e.clientX, e.clientY);
                return;
            }

            this.openMenu('task', null, e.clientX, e.clientY);
        }
    }

    cellSelected(row, col, id) {
        const s = this.selection;
        if (s.rows) {
            return (id !== null) && this.isSelected(id, row);
        }

        if (s.active && (s.active.row === row) && (s.active.col === col)) {
            return true;
        }

        if (!s.cols || (s.from < 0)) {
            return false;
        }

        const columns = this.columns();
        const index = columns.indexOf(col);
        return (row >= Math.min(s.from, s.to)) && (row <= Math.max(s.from, s.to)) &&
            (index >= Math.min(columns.indexOf(s.cols[0]), columns.indexOf(s.cols[1]))) && (index <= Math.max(columns.indexOf(s.cols[0]), columns.indexOf(s.cols[1])));
    }

    keyMenu() {
        if (this.selection.links.size > 0) {
            const [predecessor, successor] = splitKey([...this.selection.links][0]);
            const path = this.linkPath(predecessor, successor);
            const rect = (path ?? this.root).getBoundingClientRect();
            this.openMenu('dependency', null, rect.left + (rect.width / 2), rect.top + (rect.height / 2), true);
            return;
        }

        const cell = this.root.querySelector('.mussel-gantt-active');
        if (cell) {
            const rect = cell.getBoundingClientRect();
            this.openMenu(cell.classList.contains('mussel-gantt-number') ? 'task' : 'cell', cell.dataset.col, rect.left, rect.bottom, true);
            return;
        }

        const bar = this.root.querySelector(`.mussel-gantt-chart .mussel-gantt-task.${Selected}`);
        const rect = (bar ?? this.root).getBoundingClientRect();
        this.openMenu('task', null, rect.left, rect.bottom, true);
    }

    async openMenu(kind, columnId, x, y, byKey) {
        this.closeMenu();
        const ticket = (this.menuTicket ?? 0) + 1;
        this.menuTicket = ticket;
        let entries = [];
        try {
            entries = await this.answered(this.dotnet.invokeMethodAsync('MenuAsync', kind, columnId ?? null, this.selectionPayload()));
        } catch {
            return;
        }

        if ((ticket !== this.menuTicket) || this.disposed || !entries?.length) {
            return;
        }

        const element = html('div', 'mussel-gantt-menu');
        element.setAttribute('role', 'menu');
        entries.forEach((entry, index) => {
            if (!entry.name) {
                const separator = html('div', 'mussel-gantt-menu-separator');
                separator.setAttribute('role', 'separator');
                element.append(separator);
                return;
            }

            const item = html('div', 'mussel-gantt-menu-item');
            item.setAttribute('role', 'menuitem');
            item.dataset.index = String(index);
            if (!entry.enabled) {
                item.setAttribute('aria-disabled', 'true');
            }

            item.append(html('span', 'mussel-gantt-menu-label', entry.label));
            if (entry.key) {
                item.append(html('span', 'mussel-gantt-menu-key', entry.key));
            }

            element.append(item);
        });
        element.addEventListener('click', ev => {
            const item = ev.target.closest('.mussel-gantt-menu-item');
            if (item) {
                this.runMenu(Number(item.dataset.index));
            }
        });
        element.addEventListener('pointerover', ev => {
            const item = ev.target.closest('.mussel-gantt-menu-item');
            if (item && !item.hasAttribute('aria-disabled')) {
                this.highlightMenu(Number(item.dataset.index));
            }
        });
        element.addEventListener('contextmenu', ev => ev.preventDefault());
        this.float().append(element);
        this.menu = { element, entries, index: -1 };
        const box = element.getBoundingClientRect();
        const left = x + box.width > window.innerWidth ? x - box.width : x;
        const top = y + box.height > window.innerHeight ? y - box.height : y;
        element.style.left = `${Math.round(Math.max(0, Math.min(left, window.innerWidth - box.width)))}px`;
        element.style.top = `${Math.round(Math.max(0, Math.min(top, window.innerHeight - box.height)))}px`;
        if (byKey) {
            this.highlightMenu(nextMenuIndex(entries, -1, 1));
        }
    }

    highlightMenu(index) {
        if (!this.menu) {
            return;
        }

        this.menu.index = index;
        for (const item of this.menu.element.querySelectorAll('.mussel-gantt-menu-item')) {
            item.classList.toggle('mussel-gantt-menu-focus', Number(item.dataset.index) === index);
        }
    }

    closeMenu() {
        if (!this.menu) {
            return;
        }

        this.menu.element.remove();
        this.menu = null;
    }

    menuKey(e) {
        const menu = this.menu;
        switch (e.key) {
            case 'ArrowDown':
            case 'ArrowUp':
                this.highlightMenu(nextMenuIndex(menu.entries, menu.index, e.key === 'ArrowDown' ? 1 : -1));
                return true;
            case 'Home':
            case 'End':
                this.highlightMenu(nextMenuIndex(menu.entries, -1, e.key === 'Home' ? 1 : -1));
                return true;
            case 'Enter':
            case ' ':
                if (menu.index >= 0) {
                    this.runMenu(menu.index);
                } else {
                    this.closeMenu();
                }

                return true;
            case 'Escape':
            case 'Tab':
                this.closeMenu();
                return true;
            case 'Shift':
            case 'Control':
            case 'Alt':
            case 'Meta':
            case 'ContextMenu':
                return true;
            case 'F10':
                return e.shiftKey;
            default:
                this.closeMenu();
                return false;
        }
    }

    runMenu(index) {
        const entry = this.menu?.entries[index];
        if (!entry?.name || !entry.enabled) {
            return;
        }

        this.closeMenu();
        if (entry.name === 'Paste') {
            this.menuPaste();
            return;
        }

        const selection = this.selectionPayload();
        this.chain = this.chain.then(async () => {
            await this.idle();
            await this.answered(this.dotnet.invokeMethodAsync('MenuItemAsync', entry.name, entry.argument ?? null, selection));
        }).catch(() => { });
    }

    menuPaste() {
        const read = navigator.clipboard?.readText?.();
        if (!read) {
            this.runCommand(this.command('Paste'));
            return;
        }

        read.then(text => {
            if ((this.copiedText !== null) && sameText(text, this.copiedText)) {
                this.runCommand(this.command('Paste'));
            }
        }).catch(() => this.runCommand(this.command('Paste')));
    }

    openDependency(info) {
        this.closeDialog();
        const texts = this.texts;
        const element = html('div', 'mussel-gantt-dialog');
        element.setAttribute('role', 'dialog');
        element.setAttribute('aria-modal', 'true');
        element.setAttribute('aria-label', texts.dependencyTitle ?? '');
        element.append(html('div', 'mussel-gantt-dialog-title', texts.dependencyTitle ?? ''));
        const grid = html('div', 'mussel-gantt-dialog-grid');
        grid.append(html('span', 'mussel-gantt-dialog-label', texts.predecessorLabel ?? ''), html('span', 'mussel-gantt-dialog-value', info.predecessor));
        grid.append(html('span', 'mussel-gantt-dialog-label', texts.successorLabel ?? ''), html('span', 'mussel-gantt-dialog-value', info.successor));
        const typeLabel = html('label', 'mussel-gantt-dialog-label', texts.typeLabel ?? '');
        const select = html('select', 'mussel-gantt-dialog-type');
        (texts.dependencyTypes ?? LinkTypeNames).forEach((name, index) => {
            const option = html('option', null, name);
            option.value = String(index);
            option.selected = index === info.type;
            select.append(option);
        });
        const lagLabel = html('label', 'mussel-gantt-dialog-label', texts.lagLabel ?? '');
        const lag = html('input', 'mussel-gantt-dialog-lag');
        lag.type = 'text';
        lag.value = info.lag;
        const id = `mussel-gantt-dialog-${Math.random().toString(36).slice(2)}`;
        select.id = `${id}-type`;
        lag.id = `${id}-lag`;
        typeLabel.htmlFor = select.id;
        lagLabel.htmlFor = lag.id;
        grid.append(typeLabel, select, lagLabel, lag);
        element.append(grid);
        const reason = html('div', 'mussel-gantt-dialog-reason');
        reason.hidden = true;
        reason.setAttribute('role', 'alert');
        element.append(reason);
        const buttons = html('div', 'mussel-gantt-dialog-buttons');
        const remove = html('button', 'mussel-gantt-dialog-delete', texts.deleteText ?? '');
        const ok = html('button', 'mussel-gantt-dialog-ok', texts.okText ?? '');
        const cancel = html('button', 'mussel-gantt-dialog-cancel', texts.cancelText ?? '');
        for (const button of [remove, ok, cancel]) {
            button.type = 'button';
        }

        buttons.append(remove, html('span', 'mussel-gantt-dialog-space'), ok, cancel);
        element.append(buttons);
        const submit = async () => {
            if (this.state.readOnly) {
                return;
            }

            ok.disabled = true;
            let result = null;
            try {
                result = await this.answered(this.dotnet.invokeMethodAsync('CommitDependencyAsync', info.predecessorId, info.successorId, Number(select.value), lag.value, this.rejections));
            } catch {
                result = null;
            }

            ok.disabled = false;
            if (result) {
                this.rejections = result.rejections;
            }

            if (result?.accepted) {
                this.closeDialog();
                this.focus();
                return;
            }

            reason.textContent = result?.reason ?? '';
            reason.hidden = !result?.reason;
        };
        ok.addEventListener('click', submit);
        cancel.addEventListener('click', () => {
            this.closeDialog();
            this.focus();
        });
        remove.addEventListener('click', () => {
            this.closeDialog();
            this.focus();
            this.selection = { ...emptySelection(), active: this.selection.active, links: new Set([linkKey(info.predecessorId, info.successorId)]) };
            this.applySelection();
            this.runCommand(this.command('Delete'), null, true);
        });
        element.addEventListener('keydown', ev => {
            if (ev.key === 'Escape') {
                ev.preventDefault();
                ev.stopPropagation();
                this.closeDialog();
                this.focus();
            } else if ((ev.key === 'Enter') && !(ev.target instanceof HTMLButtonElement)) {
                ev.preventDefault();
                submit();
            }
        });
        remove.disabled = this.state.readOnly;
        ok.disabled = this.state.readOnly;
        select.disabled = this.state.readOnly;
        lag.disabled = this.state.readOnly;
        this.float().append(element);
        const rect = this.root.getBoundingClientRect();
        element.style.left = `${Math.round(rect.left + (rect.width / 2))}px`;
        element.style.top = `${Math.round(rect.top + (rect.height / 2))}px`;
        this.dialog = { element };
        select.focus();
    }

    closeDialog() {
        if (!this.dialog) {
            return;
        }

        this.dialog.element.remove();
        this.dialog = null;
    }

    touchDown(e) {
        this.touches.set(e.pointerId, { x: e.clientX, y: e.clientY });
        const release = () => {
            this.touches.delete(e.pointerId);
            if (this.touches.size < 2) {
                this.endPinch();
            }
        };
        const target = this.scroller;
        try {
            target.setPointerCapture(e.pointerId);
        } catch {
        }

        const move = ev => {
            if (ev.pointerId !== e.pointerId) {
                return;
            }

            this.touches.set(ev.pointerId, { x: ev.clientX, y: ev.clientY });
            if (this.pinch) {
                this.movePinch();
            }
        };
        const up = ev => {
            if (ev.pointerId !== e.pointerId) {
                return;
            }

            target.removeEventListener('pointermove', move);
            target.removeEventListener('pointerup', up);
            target.removeEventListener('pointercancel', up);
            release();
        };
        target.addEventListener('pointermove', move);
        target.addEventListener('pointerup', up);
        target.addEventListener('pointercancel', up);
        if (this.touches.size === 2) {
            this.cancelDrag();
            this.startPinch();
            return;
        }

        if (this.touches.size > 2) {
            return;
        }

        this.hideReason();
        const cell = e.target.closest('.mussel-gantt-table .mussel-gantt-cell');
        if (cell || e.target.closest('.mussel-gantt-table, .mussel-gantt-corner')) {
            this.tablePress(e, cell);
            return;
        }

        if (e.target.closest('.mussel-gantt-body, .mussel-gantt-head')) {
            this.focus();
            this.bodyDown(e, true);
        }
    }

    tablePress(e, cell) {
        const start = { x: e.clientX, y: e.clientY };
        const scroll = { top: this.scroller.scrollTop };
        const shift = this.shift;
        let moved = false;
        const target = this.scroller;
        const move = ev => {
            if (ev.pointerId !== e.pointerId) {
                return;
            }

            const dx = ev.clientX - start.x;
            const dy = ev.clientY - start.y;
            if (!moved && (Math.hypot(dx, dy) > TouchSlop)) {
                moved = true;
            }

            if (moved && !this.pinch) {
                this.setShift(shift - dx);
                this.scroller.scrollTop = scroll.top - dy;
            }
        };
        const up = ev => {
            if (ev.pointerId !== e.pointerId) {
                return;
            }

            target.removeEventListener('pointermove', move);
            target.removeEventListener('pointerup', up);
            target.removeEventListener('pointercancel', up);
            if (!moved && (ev.type === 'pointerup') && cell && !this.pinch) {
                this.focus();
                this.cellDown(cell, ev);
            }
        };
        target.addEventListener('pointermove', move);
        target.addEventListener('pointerup', up);
        target.addEventListener('pointercancel', up);
    }

    startPinch() {
        if (!this.part('body') || this.zoom?.sent) {
            return;
        }

        const [a, b] = [...this.touches.values()];
        const rect = this.scroller.getBoundingClientRect();
        const offset = Math.max(0, ((a.x + b.x) / 2) - rect.left - this.tableWidth());
        if (!this.zoom) {
            this.beginZoom(offset);
        }

        this.pinch = { distance: Math.max(1, Math.hypot(a.x - b.x, a.y - b.y)), scale: this.zoom.scale };
    }

    movePinch() {
        if (!this.pinch || !this.zoom || this.zoom.sent) {
            return;
        }

        const [a, b] = [...this.touches.values()];
        const ratio = Math.hypot(a.x - b.x, a.y - b.y) / this.pinch.distance;
        this.scaleZoom(this.zoom.base * this.pinch.scale * ratio);
    }

    endPinch() {
        if (!this.pinch) {
            return;
        }

        this.pinch = null;
        this.settleZoom();
    }

    capture(e, target, move, finish) {
        e.preventDefault();
        target.setPointerCapture(e.pointerId);
        const onMove = ev => move(ev);
        const onUp = ev => {
            cleanup();
            finish(ev.type === 'pointerup');
        };
        const onKey = ev => {
            if (ev.key === 'Escape') {
                cleanup();
                finish(false);
            }
        };
        const cleanup = () => {
            target.removeEventListener('pointermove', onMove);
            target.removeEventListener('pointerup', onUp);
            target.removeEventListener('pointercancel', onUp);
            window.removeEventListener('keydown', onKey, true);
            if (target.hasPointerCapture?.(e.pointerId)) {
                target.releasePointerCapture(e.pointerId);
            }
        };
        target.addEventListener('pointermove', onMove);
        target.addEventListener('pointerup', onUp);
        target.addEventListener('pointercancel', onUp);
        window.addEventListener('keydown', onKey, true);
        return cleanup;
    }

    setLive(name, value, elements, expected, commit) {
        for (const element of elements) {
            element?.style.setProperty(name, value);
        }

        this.live = {
            name,
            expected,
            cleanup: () => {
                for (const element of elements) {
                    element?.style.removeProperty(name);
                }
            },
            commit
        };
    }

    settleLive() {
        const live = this.live;
        if (live && (live.expected === null || this.root.style.getPropertyValue(live.name).trim() === live.expected)) {
            live.cleanup();
            this.live = null;
        }
    }

    dragSplitter(e) {
        const splitter = e.target.closest('.mussel-gantt-splitter');
        const start = this.part('table')?.offsetWidth ?? 0;
        const startX = e.clientX;
        let width = start;
        const max = Math.max(this.options.minTableWidth, this.root.clientWidth - 40);
        const apply = value => {
            const text = `${value}px`;
            for (const element of [this.scroller, this.part('tablebar'), splitter]) {
                element?.style.setProperty('--mussel-gantt-table-width', text);
            }
        };
        this.live?.cleanup();
        this.live = null;
        this.capture(e, splitter, ev => {
            width = Math.round(Math.min(max, Math.max(this.options.minTableWidth, start + ev.clientX - startX)));
            apply(width);
            this.layout();
        }, done => {
            const elements = [this.scroller, this.part('tablebar'), splitter];
            if (!done || (width === start)) {
                for (const element of elements) {
                    element?.style.removeProperty('--mussel-gantt-table-width');
                }

                this.layout();
                return;
            }

            this.setLive('--mussel-gantt-table-width', `${width}px`, elements, `${width}px`);
            this.call('SetTableWidthAsync', width);
            this.request();
        });
    }

    dragColumn(e, handle) {
        const cell = handle.closest('.mussel-gantt-colhead');
        const index = Number(cell.getAttribute('aria-colindex')) - 1;
        const name = `--mussel-gantt-col-${index}`;
        const start = cell.offsetWidth;
        const startX = e.clientX;
        let width = start;
        this.live?.cleanup();
        this.live = null;
        this.capture(e, handle, ev => {
            width = Math.round(Math.max(this.options.minColumnWidth, start + ev.clientX - startX));
            this.scroller.style.setProperty(name, `${width}px`);
            this.layout();
        }, done => {
            if (!done || (width === start)) {
                this.scroller.style.removeProperty(name);
                this.layout();
                return;
            }

            this.setLive(name, `${width}px`, [this.scroller], `${width}px`);
            this.call('SetColumnWidthAsync', cell.dataset.col, width);
        });
    }
}
