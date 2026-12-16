// The disk bar: draws the partitions and lets you drag the right-hand edge of each one.
// Sizes are kept in MB, so the bar can be any width: it is simply redrawn when the window
// changes size. This part runs in the browser, so it's JavaScript rather than PowerShell.
(function () {
    const MIN_PARTITION_MB = 100;   // smallest size a partition can be dragged to

    function setUp(bar) {
        const disk = {
            sizeMB: Number(bar.dataset.sizeMb),
            bootMB: Number(bar.dataset.bootMb),
            amigaMB: Number(bar.dataset.amigaMb),
            dragging: null          // null, 'bootEnd' or 'amigaEnd'
        };

        bar.innerHTML =
            '<div class="block boot">Boot (FAT32)</div>' +
            '<div class="block amiga">Amiga (ID 76)</div>' +
            '<div class="block free">Free space</div>' +
            '<div class="grip" data-edge="bootEnd"></div>' +
            '<div class="grip" data-edge="amigaEnd"></div>';
        const [boot, amiga, free] = bar.querySelectorAll('.block');
        const [bootGrip, amigaGrip] = bar.querySelectorAll('.grip');
        const sizes = document.getElementById('disk-sizes');

        const percent = (mb) => (mb / disk.sizeMB * 100) + '%';
        const gb = (mb) => (mb / 1024).toFixed(2) + ' GB';

        function draw() {
            const amigaEnd = disk.bootMB + disk.amigaMB;
            boot.style.left = '0';               boot.style.width = percent(disk.bootMB);
            amiga.style.left = percent(disk.bootMB); amiga.style.width = percent(disk.amigaMB);
            free.style.left = percent(amigaEnd); free.style.width = percent(disk.sizeMB - amigaEnd);
            bootGrip.style.left = percent(disk.bootMB);
            amigaGrip.style.left = percent(amigaEnd);
            // Hide labels that don't fit.
            for (const block of [boot, amiga, free]) {
                block.style.color = block.getBoundingClientRect().width > 90 ? '' : 'transparent';
            }
            sizes.textContent = 'Boot (FAT32): ' + gb(disk.bootMB) + '     Amiga (ID 76): ' +
                gb(disk.amigaMB) + '     Free: ' + gb(disk.sizeMB - amigaEnd);
        }

        const clamp = (value, low, high) => Math.max(low, Math.min(value, high));

        bar.addEventListener('pointerdown', (e) => {
            if (!e.target.classList.contains('grip')) return;
            disk.dragging = e.target.dataset.edge;
            bar.setPointerCapture(e.pointerId);
        });
        bar.addEventListener('pointerup', () => { disk.dragging = null; });
        bar.addEventListener('pointermove', (e) => {
            if (!disk.dragging) return;
            const rect = bar.getBoundingClientRect();
            const mouseMB = Math.round((e.clientX - rect.left) / rect.width * disk.sizeMB);
            if (disk.dragging === 'bootEnd') {
                // Boot partition grows or shrinks; the Amiga partition keeps its size and moves.
                disk.bootMB = clamp(mouseMB, MIN_PARTITION_MB, disk.sizeMB - disk.amigaMB);
            } else {
                // Amiga partition grows into, or gives back, free space.
                disk.amigaMB = clamp(mouseMB - disk.bootMB, MIN_PARTITION_MB, disk.sizeMB - disk.bootMB);
            }
            draw();
        });
        window.addEventListener('resize', draw);
        draw();
    }

    // Pode.Web builds the page after this script loads, so wait for the bar to appear.
    const observer = new MutationObserver(() => {
        const bar = document.getElementById('disk-bar');
        if (bar && !bar.dataset.ready) { bar.dataset.ready = '1'; setUp(bar); }
    });
    observer.observe(document.documentElement, { childList: true, subtree: true });
})();
