"""The disk bar: draws the partitions and lets you drag the right-hand edge of each one.

Sizes are kept in MB, so the bar can be any width: it is simply redrawn when the window
changes size.
"""
from PySide6.QtCore import Qt, QRectF, Signal
from PySide6.QtGui import QColor, QPainter, QPen
from PySide6.QtWidgets import QWidget

MIN_PARTITION_MB = 100  # smallest size a partition can be dragged to
GRAB_DISTANCE = 6       # how close (in pixels) the mouse must be to an edge

BOOT_COLOUR = QColor("#FFE6A0")
AMIGA_COLOUR = QColor("#9EC3F0")
FREE_COLOUR = QColor("#EEEEEE")


class PartitionBar(QWidget):
    sizes_changed = Signal()  # sent whenever a partition changes size

    def __init__(self, parent=None):
        super().__init__(parent)
        self.disk_size_mb = 32 * 1024
        self.boot_mb = 1024
        self.amiga_mb = 24 * 1024
        self.dragging = None  # None, "boot_end" or "amiga_end"
        self.setMouseTracking(True)  # get mouse moves even when no button is held

    def set_disk(self, disk_size_mb, boot_mb, amiga_mb):
        self.disk_size_mb, self.boot_mb, self.amiga_mb = disk_size_mb, boot_mb, amiga_mb
        self.update()

    @property
    def free_mb(self):
        return self.disk_size_mb - self.boot_mb - self.amiga_mb

    # Converts between MB and pixels across the width of the bar.
    def to_pixels(self, mb):
        return (self.width() - 1) * mb / self.disk_size_mb

    def to_mb(self, pixels):
        return round(pixels / (self.width() - 1) * self.disk_size_mb)

    def paintEvent(self, event):
        painter = QPainter(self)
        painter.setPen(QPen(Qt.black, 1))
        h = self.height() - 1
        boot_end = self.to_pixels(self.boot_mb)
        amiga_end = self.to_pixels(self.boot_mb + self.amiga_mb)

        self.draw_block(painter, 0, boot_end, h, BOOT_COLOUR, "Boot (FAT32)")
        self.draw_block(painter, boot_end, amiga_end, h, AMIGA_COLOUR, "Amiga (ID 76)")
        self.draw_block(painter, amiga_end, self.width() - 1, h, FREE_COLOUR, "Free space")

    @staticmethod
    def draw_block(painter, left, right, h, colour, label):
        rect = QRectF(left, 0, max(0, right - left), h)
        painter.fillRect(rect, colour)
        painter.drawRect(rect)
        if painter.fontMetrics().horizontalAdvance(label) + 8 < rect.width():  # only if it fits
            painter.drawText(rect, Qt.AlignCenter, label)

    def edge_at(self, x):
        if abs(x - self.to_pixels(self.boot_mb + self.amiga_mb)) <= GRAB_DISTANCE:
            return "amiga_end"
        if abs(x - self.to_pixels(self.boot_mb)) <= GRAB_DISTANCE:
            return "boot_end"
        return None

    def mousePressEvent(self, event):
        self.dragging = self.edge_at(event.position().x())

    def mouseReleaseEvent(self, event):
        self.dragging = None

    def mouseMoveEvent(self, event):
        x = event.position().x()

        # Show a resize cursor when over an edge.
        if self.dragging or self.edge_at(x):
            self.setCursor(Qt.SizeHorCursor)
        else:
            self.unsetCursor()

        if not self.dragging:
            return

        mouse_mb = self.to_mb(x)
        if self.dragging == "boot_end":
            # Boot partition grows or shrinks; the Amiga partition keeps its size and moves.
            self.boot_mb = clamp(mouse_mb, MIN_PARTITION_MB, self.disk_size_mb - self.amiga_mb)
        else:
            # Amiga partition grows into, or gives back, free space.
            self.amiga_mb = clamp(mouse_mb - self.boot_mb, MIN_PARTITION_MB,
                                  self.disk_size_mb - self.boot_mb)

        self.update()
        self.sizes_changed.emit()


def clamp(value, low, high):
    return max(low, min(value, high))
