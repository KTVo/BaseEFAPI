import sys

import pandas as pd

class ProcessAdministratorData:
    @staticmethod
    def __rename_columns(df: pd.DataFrame) -> pd.DataFrame:
        '''
        PURPOSE: RENAME COLUMNS IN THE DATAFRAME
        '''
        column_map = {
            "CDS Code": "CDSCode",
            "Record Type": "OrganizationType",
            "Name": "Name",
            "Status": "ActiveStatus",
            "Admin Name": "AdministratorName",
            "Public Yes/No": "IsPublic",
            "Website": "Website",
            "Address": "Address",
            "Phone": "Phone",
            "Phone Extension": "PhoneExtension",
            "Administrator Phone": "AdministratorPhone",
            "Administrator Phone Ext.": "AdministratorPhoneExtension"
        }
        df.rename(columns=column_map, inplace=True)

        return df

    @staticmethod
    def __calculate_active_status(df: pd.DataFrame) -> pd.DataFrame:
        '''
        PURPOSE: CALCULATE ACTIVE STATUS BASED ON THE "ActiveStatus" COLUMN
        '''

        df["IsActive"] = df["ActiveStatus"].apply(lambda x: True if x == "Active" else False)

        return df

    @staticmethod
    def process_data(df: pd.DataFrame) -> bool:
        '''
        PURPOSE: PROCESS THE DATAFRAME BY RENAMING COLUMNS AND CALCULATING ACTIVE STATUS
        '''
        try:
            df = ProcessAdministratorData.__rename_columns(df)
            df = ProcessAdministratorData.__calculate_active_status(df)

            print(df.to_json(orient="records"), flush=True)
        except Exception as e:
            print(f"Error processing data: {e}", file=sys.stderr)
            return False

        return True
