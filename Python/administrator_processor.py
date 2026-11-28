class ProcessAdministratorData:
    @staticmethod
    def rename_columns(df: pd.DataFrame) -> pd:
        '''
        PURPOSE: RENAME COLUMNS IN THE DATAFRAME
        '''
        column_map = {

        }
        df.rename(column_map)

        return df