"""Emu68 Imager trial (Python + PySide6).

What happens when you use the window: this is the equivalent of the UIActions scripts in the
current imager. The layout itself is in main_window.ui.
"""
import sys
from pathlib import Path

from PySide6.QtCore import QObject, QThread, Signal
from PySide6.QtUiTools import QUiLoader
from PySide6.QtWidgets import QApplication, QHeaderView, QTableWidgetItem

import hst_imager
import releases
from partition_bar import PartitionBar


class Worker(QThread):
    """Runs a slow job (download, HST Imager) without freezing the window."""
    finished_with = Signal(object)

    def __init__(self, job):
        super().__init__()
        self.job = job

    def run(self):
        try:
            self.finished_with.emit(self.job())
        except Exception as error:
            self.finished_with.emit(error)


class MainWindow(QObject):
    def __init__(self):
        super().__init__()
        loader = QUiLoader()
        loader.registerCustomWidget(PartitionBar)
        self.ui = loader.load(str(hst_imager.app_folder() / "main_window.ui"))
        self.workers = []

        # 1. Partition bar: a 32 GB disk with a 1 GB FAT32 boot partition, a 24 GB Amiga
        #    partition and the rest left free.
        self.ui.diskBar.set_disk(disk_size_mb=32 * 1024, boot_mb=1024, amiga_mb=24 * 1024)
        self.ui.diskBar.sizes_changed.connect(self.show_sizes)
        self.show_sizes()

        # 2. Load the releases table.
        header = self.ui.releasesTable.horizontalHeader()
        header.setSectionResizeMode(QHeaderView.Stretch)
        self.run_in_background(releases.download_releases, self.show_releases)

        # 3. List disks button.
        self.ui.listDisksButton.clicked.connect(self.list_disks)

    def show_sizes(self):
        bar = self.ui.diskBar
        self.ui.sizesText.setText(f"Boot (FAT32): {gb(bar.boot_mb)}     "
                                  f"Amiga (ID 76): {gb(bar.amiga_mb)}     "
                                  f"Free: {gb(bar.free_mb)}")

    def show_releases(self, result):
        if isinstance(result, Exception):
            self.ui.releasesTitle.setText(
                f"<b>Software releases: could not download the list - {result}</b>")
            return
        table = self.ui.releasesTable
        table.setRowCount(len(result))
        for row, release in enumerate(result):
            for column, value in enumerate((release.package, release.version, release.file_name)):
                table.setItem(row, column, QTableWidgetItem(value))
        self.ui.releasesTitle.setText(
            f"<b>Software releases ({len(result)}, from SoftwareReleases.csv)</b>")

    def list_disks(self):
        self.ui.listDisksButton.setEnabled(False)
        self.ui.hstOutput.setPlainText("Running HST Imager...")
        self.run_in_background(hst_imager.list_disks, self.show_disks)

    def show_disks(self, text):
        self.ui.hstOutput.setPlainText(str(text))
        self.ui.listDisksButton.setEnabled(True)

    def run_in_background(self, job, when_done):
        worker = Worker(job)
        worker.finished_with.connect(when_done)
        self.workers.append(worker)  # keep it alive until it has finished
        worker.start()


def gb(mb):
    return f"{mb / 1024:.2f} GB"


if __name__ == "__main__":
    app = QApplication(sys.argv)
    window = MainWindow()
    window.ui.show()
    sys.exit(app.exec())
