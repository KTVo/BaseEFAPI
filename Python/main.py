import argparse
import sys

from services.administrator_transforms import ProcessAdministratorData
from services.file_reader import get_raw_data


def main() -> int:
    parser = argparse.ArgumentParser(description="Process administrator data as JSON.")
    parser.add_argument("file_path", help="Path to the input CSV or Excel file")
    parser.add_argument("--format", required=True, choices=("csv", "xls", "xlsx"))
    args = parser.parse_args()

    try:
        df = get_raw_data(args)
    except Exception as exc:
        print(f"Error reading data: {exc}", file=sys.stderr)
        return 1

    # Process the data and output as JSON
    isSuccess: bool = ProcessAdministratorData.process_data(df)
    
    if isSuccess == False:
        return 1
    
    return 0


if __name__ == "__main__":
    sys.exit(main())
