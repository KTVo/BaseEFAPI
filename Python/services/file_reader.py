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
