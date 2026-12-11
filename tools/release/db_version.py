#!/usr/bin/env python3
"""Prints the db_version stored in a Unravel dictionary database."""
import sqlite3
import sys

print(sqlite3.connect(sys.argv[1]).execute("select value from meta where key = 'db_version'").fetchone()[0])
