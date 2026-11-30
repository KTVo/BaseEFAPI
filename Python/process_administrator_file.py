import argparse
import sys
from pathlib import Path

import pandas as pd


def get_raw_data(args) -> pd.DataFrame:
    '''
    PURPOSE: STORES THE DATA IN MEMORY AS A DATA FRAME
    '''
    if args.format == "csv":
        data = pd.read_csv(
            args.file_path,
            dtype=str,
            keep_default_na=False,
            encoding="utf-8-sig",
        )
    elif args.format == "xls" or args.format == "xlsx":
        data = pd.read_excel(
            args.file_path,
            engine="xlrd" if args.format == "xls" else "openpyxl",
            dtype=str,
            keep_default_na=False,
        )
    else:
        error_message = f"FILE TYPE IS {args.format} MUST BE CSV, XLS, OR XLSX!"
        raise ValueError(error_message)

    return data

def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("file_path", type=Path)
    parser.add_argument("--format", choices=["csv", "xlsx", "xls"], required=True)
    args = parser.parse_args()

    try:
        if not args.file_path.is_file():
            raise FileNotFoundError("The input file does not exist.")

        # LOADS RAW DATA FROM FILE INTO MEMORY
        data: pd.DataFrame = get_raw_data(args)

        data.to_json(sys.stdout, orient="records")

        return 0
    except Exception as e:
        print(f"File processing failed: {e}", file=sys.stderr)
        return 1

if __name__ == "__main__":
    sys.exit(main())
