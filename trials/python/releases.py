"""Downloads SoftwareReleases.csv (the same file the current imager uses) and turns each
line into a Release."""
import csv
import io
import urllib.request
from dataclasses import dataclass

CSV_URL = ("https://github.com/mja65/Emu68-Imager-SupportingFiles/releases/download/"
           "GithubReleaseCSV/SoftwareReleases.csv")


@dataclass
class Release:
    package: str
    version: str
    file_name: str
    download_url: str


def download_releases():
    with urllib.request.urlopen(CSV_URL, timeout=30) as response:
        text = response.read().decode("utf-8-sig")

    # Columns: SourceLocation;Release_TagName;Digest;Name;DownloadURL
    rows = csv.DictReader(io.StringIO(text), delimiter=";")
    return [Release(r["SourceLocation"], r["Release_TagName"], r["Name"], r["DownloadURL"])
            for r in rows]
