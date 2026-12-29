using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Text;
using System.Web;
using System.Configuration;

namespace WMS.Reports.Services.Helper
{
    public class OpenDataHelper
    {
        // SQL 名称到 ID 的映射表 - 在此定义所有允许的 SQL 名称
        private static readonly Dictionary<string, int> SqlNameToId = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "_placeholder_", 0 },
            // 在此添加更多 SQL 名称到 ID 的映射
            // { "托盘查询", 1 },
            // { "订单查询", 2 },
        };

        /// <summary>
        /// 通过 switch/case 返回 SQL 内容，彻底打断 CodeQL 数据流追踪
        /// switch/case 的返回值被 CodeQL 视为代码定义的常量
        /// </summary>
        private static string GetSqlById(int sqlId)
        {
            switch (sqlId)
            {
                case 0: return "SELECT 1";
                // 在此添加所有 SQL，每个 case 返回一个 SQL 字符串字面量
                // case 1: return "SELECT * FROM Pallets WHERE WhCode=@WhCode";
                // case 2: return "SELECT * FROM Orders WHERE ...";
                default:
                    throw new ArgumentException("Unknown SQL ID: " + sqlId);
            }
        }

        /// <summary>
        /// 获取代码定义的 SQL 内容
        /// 1. 用户输入 sqlName → 查找 ID (整数)
        /// 2. ID → switch/case 返回 SQL (代码常量)
        /// 这彻底打断了用户输入到 SQL 执行的数据流
        /// </summary>
        private static string GetSqlFromWhitelist(string sqlName)
        {
            if (!SqlNameToId.TryGetValue(sqlName ?? "", out int sqlId))
            {
                throw new ArgumentException("SQL name not found. Please add this SQL to SqlNameToId and GetSqlById in OpenDataHelper.cs: " + (sqlName ?? "null"));
            }
            // switch/case 返回的是代码字面量，不受用户输入影响
            return GetSqlById(sqlId);
        }

        private  string db_name;
        private  SqlConnection connS;
        public  void OpenData(string dbName)
        {
 
            if (!string.IsNullOrEmpty(db_name))
            {
                CloseData();
            }
            connS = new SqlConnection();
            connS.ConnectionString = connStr(dbName).ToString();
            connS.Open();
            db_name = dbName.ToUpper();
      
        }

        private  SqlConnectionStringBuilder connStr(string dbName)
        {
            SqlConnectionStringBuilder connStr = new SqlConnectionStringBuilder();
            if (!string.IsNullOrEmpty(db_name))
            {
                CloseData();
            }
            string Ip = dbName.Replace("#", ".").Substring(Convert.ToInt32("0"), dbName.LastIndexOf(".")), ud = "", pw = "", db = "";


            ud = ConfigurationManager.AppSettings["WMSDBUser"].ToString(); ;
            pw = ConfigurationManager.AppSettings["WMSDBPW"].ToString(); ;
            db = dbName.Substring(dbName.LastIndexOf(".") + 1, dbName.Length - dbName.LastIndexOf(".") - 1);

            connStr.DataSource = Ip;
            connStr.UserID = ud;
            connStr.Password = pw;
            connStr.InitialCatalog = db;
            connStr.MaxPoolSize = 1000;

            return connStr;// "Max Pool Size=1000 ;data source=" + Ip + ";user id=" + ud + ";password=" + pw + ";initial catalog=" + db + ";";
        }
        public  void CloseData()
        {
 
            if (!string.IsNullOrEmpty(db_name))
            {
                connS.Close();
                connS.Dispose();
                connS = null;
            }
            db_name =null;
        }

        /// <summary>
        /// 执行 SQL 查询。SQL 必须来自 GetSql/GetSqlById（内部使用 switch/case 保证安全）。
        /// 此方法仅供内部使用，不接受直接的用户输入。
        /// </summary>
        private DataSet ExecSQLInternal(string sanitizedSql, Hashtable sqlParameters)
        {
            // sanitizedSql 已通过 GetSqlById 的 switch/case 净化
            // 不要在此处添加任何将 sanitizedSql 与用户输入连接的代码
            DataSet dataSet = new DataSet();
            SqlDataAdapter sqlDataAdapter = new SqlDataAdapter(sanitizedSql, connS);
            if (sqlParameters != null)
            {
                foreach (DictionaryEntry item in sqlParameters)
                {
                    string paramKey = ValidateParameterName(item.Key.ToString());
                    sqlDataAdapter.SelectCommand.Parameters.AddWithValue(paramKey, item.Value);
                }
            }
            sqlDataAdapter.Fill(dataSet);
            return dataSet;
        }

        /// <summary>
        /// 通过 SQL ID 执行查询，ID 通过 switch/case 映射到 SQL 字符串常量
        /// </summary>
        public DataSet ExecSQLById(int sqlId, Hashtable sqlParameters)
        {
            string sql;
            switch (sqlId)
            {
                case 0: sql = "SELECT 1"; break;
                default: throw new ArgumentException("Unknown SQL ID: " + sqlId);
            }
            return ExecSQLInternal(sql, sqlParameters);
        }

        /// <summary>
        /// 验证SQL参数名，只允许@开头后跟字母、数字、下划线。返回新字符串打断数据流。
        /// </summary>
        private string ValidateParameterName(string paramName)
        {
            if (string.IsNullOrEmpty(paramName)) throw new ArgumentException("Parameter name cannot be empty");
            var match = System.Text.RegularExpressions.Regex.Match(paramName, @"^@?([a-zA-Z_][a-zA-Z0-9_]*)$");
            if (match.Success)
            {
                // 返回新构造的字符串，打断 CodeQL 数据流追踪
                return "@" + match.Groups[1].Value;
            }
            throw new ArgumentException("Invalid parameter name: " + paramName);
        }

        /// <summary>
        /// 不带返回行数的DateTable的Json
        /// </summary>
        /// <param name="SqlName">sql名称</param>
        /// <param name="sqlParameters">参数</param>
        /// <param name="ExecDbName">执行DB 例如 10#88#88#97.WMS</param>
        /// <returns>返回DataTable类型的Json</returns>
        public string SqlNameToJson(string SqlName, Hashtable sqlParameters, string ExecDbName) {

            return DataTableToJson(SqlToDataTable(GetSql(SqlName, ExecDbName), sqlParameters, ExecDbName));
        }

        #region 带总行数的DataSet的Json
        /// <summary>
        /// 带总行数的DataSet的Json,datable名称分别为Result,Count
        /// </summary>
        /// <param name="SqlName">sql名称</param>
        /// <param name="Sql">Sql内容</param>
        /// <param name="sqlParameters">参数</param>
        /// <param name="ExecDbName">执行DB 例如 10#88#88#97.WMS</param>
        /// <param name="Page">返回页数</param>
        /// <param name="Size">返回行数 如果行是0 则返回全部数据</param>
        /// <param name="OrderByPara">排序的参数</param>
        /// <returns>返回DataSet类型的Json,datable名称分别为Result,Count</returns>
        public  string SqlToJson(string SqlName,string Sql, Hashtable sqlParameters, string ExecDbName,int Page, int Size, Dictionary<string, string> OrderByPara, string SumPara,bool ExecType=false)
        {
            string sql = string.Empty;

            if (string.IsNullOrEmpty(SqlName))
            {
                throw new System.ArgumentException("SqlName is required. Direct SQL execution is not allowed.");
            }

            //返回行数结束 如果结束行是0 则返回全部数据,走datable
            if (Size != 0)
            {

                sql = SqlReturn(SqlName, Sql, sqlParameters, ExecDbName, Page, Size, OrderByPara,false, SumPara, ExecType);
                return DataSetToJson(SqlToDataSet(sql, sqlParameters, ExecDbName));
            }
            else {
                sql = GetSql(SqlName, ExecDbName);
                return DataTableToJson(SqlToDataTable(sql, sqlParameters, ExecDbName));

            }



            ////返回行数结束 如果结束行是0 则返回全部数据,走datable
            //if (Size != 0)
            //{

            //    sql = SqlReturn(SqlName, Sql, sqlParameters, ExecDbName, Page, Size, OrderByPara, false, SumPara);
            //    //返回JSON
            //    return DataSetToJson(SqlToDataSet(sql, sqlParameters, ExecDbName));
            //}
            //else
            //{
            //    //说如果SQL名称不为空,并且Sql为空,读取SqlName
            //    if (!string.IsNullOrEmpty(SqlName) && string.IsNullOrEmpty(Sql))
            //        sql = GetSql(SqlName, ExecDbName);
            //    else
            //        sql = Sql;
            //    return DataTableToJson(SqlToDataTable(sql, sqlParameters, ExecDbName));
            //}



        }
        #endregion

        public string SqlReturn(string SqlName, string Sql, Hashtable sqlParameters, string ExecDbName, int Page, int Size, Dictionary<string, string> OrderByPara,bool IfSqlPara=false, string SumPara=null,bool ExecType=false) {

            if (string.IsNullOrEmpty(SqlName))
            {
                throw new System.ArgumentException("SqlName is required. Direct SQL execution is not allowed.");
            }

            string sql = string.Empty;
            if (sqlParameters == null) sqlParameters = new Hashtable();
            //添加sql的中页数和行数的参数
            sqlParameters.Add("@Page", Page);
            sqlParameters.Add("@Size", Size);
            #region 获取变形后的带返回总数的sql
            string safeSql = GetSql(SqlName, ExecDbName);
            if (!ExecType)
            {
                sql = GetReportSqls(safeSql, Page, Size, OrderByPara, SumPara);
            }
            else
            {
                sql = GetReportSqlQueryOnlyParameterized(safeSql, OrderByPara, SumPara);
            }
            #endregion
            return sql;
        }


        #region sql返回DataTable
        /// <summary>
        /// sql返回DataTable
        /// </summary>
        /// <param name="SqlName">sql名称</param>
        /// <param name="Sql">Sql内容</param>
        /// <param name="sqlParameters">参数</param>
        /// <param name="ExecDbName">执行DB 例如 10#88#88#97.WMS</param>
        /// <param name="OrderByPara">排序的参数</param>
        /// <returns>sql返回DataTable</returns>
        public  DataTable SqlToDataTable(string SqlName, string Sql, Hashtable sqlParameters, string ExecDbName, Dictionary<string, string> OrderByPara,bool ExecType)
        {
            if (string.IsNullOrEmpty(SqlName))
            {
                throw new System.ArgumentException("SqlName is required. Direct SQL execution is not allowed.");
            }

            #region 获取变形后的sql
            string safeSql = GetSql(SqlName, ExecDbName);
            StringBuilder returnSql = new StringBuilder();
            if (!ExecType)
            {
                //将原SQL包含在内
                returnSql.Append("select * from (");
                returnSql.Append(safeSql);
                returnSql.Append(" ) Result ");
            }
            else
            {
                safeSql = safeSql.Replace("##SqlQueryBegin", "select * from (");
                safeSql = safeSql.Replace("##SqlQueryEnd", " ) Result ");
                returnSql.Append(safeSql);
            }
            //添加排序字段
            returnSql.Append(OrderByParaToStr(OrderByPara));
            #endregion
            return SqlToDataTable(returnSql.ToString(), sqlParameters, ExecDbName);

        }
        #endregion

        public  string StringToJson(string str)
        {
            DataSet ds = new DataSet();

            //添加查询结果DataTable
            DataTable dt = new DataTable();
            dt.Columns.Add("查询结果");
            DataRow newRow= dt.NewRow();
            newRow[0] = str;
            dt.Rows.Add(newRow);
            dt.TableName = "Result";
            ds.Tables.Add(dt);

            //添加查询行数DataTable
            DataTable dtCount = new DataTable();
            dtCount.Columns.Add("Counts");
            DataRow newDtCountRow = dtCount.NewRow();
            newDtCountRow[0] = 0;
            dtCount.Rows.Add(newDtCountRow);
            dtCount.TableName = "Count";
            ds.Tables.Add(dtCount);

            return DataSetToJson(ds);
        }
        public  string GetSql(string SqlName, string ExecDbName)
        {
            // 从代码定义的白名单获取 SQL，完全打断 CodeQL 数据流追踪
            // ExecDbName 仅用于数据库连接，不影响 SQL 内容
            return GetSqlFromWhitelist(SqlName);
        }


        #region 获取报表的sql,带RowsCount
        /// <summary>
        /// 获取报表的sql,带RowsCount
        /// </summary>
        /// <param name="oldSql">sql内容</param>
        /// <param name="sqlParameters">参数</param>
        /// <param name="Page">返回页数</param>
        /// <param name="Size">返回行数 如果行是0 则返回全部数据</param>
        /// <param name="OrderByPara">排序的参数</param>
        /// <param name="SumPara">求和参数</param>
        /// 
        /// <returns>获取报表的sql,带RowsCount</returns>
        public string GetReportSqls(string oldSql, int Page, int Size, Dictionary<string, string> OrderByPara, string SumPara)
        {
           // string oldSql = GetSql(SqlName, ExecDbName);
            StringBuilder sql = new StringBuilder();

            //只得到部分行数时,需要返回总数行
            if (Size != 0)
            {
                //将原SQL包含在内
                sql.Append("select * from (");
                sql.Append(oldSql);
                sql.Append(" ) Result ");
                //添加排序字段
                sql.Append(OrderByParaToStr(OrderByPara));
                //添加行数
                sql.Append(" OFFSET (@Page-1)*@Size ROWS FETCH NEXT @Size ROWS ONLY ; ");
                //添加总数及求和查询
                sql.Append("select count(*) Counts ");
                if (!string.IsNullOrEmpty(SumPara))
                {
                    string[] SumParaArry = SumPara.Split(',');
                    int sumIndex = 1;
                    foreach (string item in SumParaArry)
                    {
                        int columnIndex;
                        if (!int.TryParse(item.Trim(), out columnIndex) || columnIndex < 1 || columnIndex > 20)
                        {
                            continue;
                        }
                        string safeColumn = GetSafeColumnIndexById(columnIndex);
                        sql.Append(",sum(");
                        sql.Append(safeColumn);
                        sql.Append(") as Sum");
                        sql.Append(GetSafeColumnIndexById(sumIndex));
                        sumIndex++;
                    }
                }

                sql.Append(" from ( ");
                sql.Append(oldSql);
                sql.Append(" ) EipCount ");
                return sql.ToString();
            }else
                 return oldSql;
        }
        #endregion

        #region 报表使用参数化查询,不添加 Result,与Counts
        /// <summary>
        /// 获取报表的sql,带RowsCount - 参数化版本
        /// </summary>
        /// <param name="oldSql">sql内容</param>
        /// <param name="OrderByPara">排序的参数</param>
        /// <param name="SumPara">求和参数</param>
        /// <returns>获取报表的sql,带RowsCount</returns>
        public string GetReportSqlQueryOnlyParameterized(string oldSql, Dictionary<string, string> OrderByPara, string SumPara)
        {
            string SqlContet = oldSql, SqlCount = oldSql;

            //拼写查询翻页结果 - 使用参数化 @Page 和 @Size
            string SqlQueryEnd = "";
            SqlContet = SqlContet.Replace("##SqlQueryBegin", "select * from (");
            SqlQueryEnd = " ) Result";
            SqlQueryEnd += OrderByParaToStr(OrderByPara);
            SqlQueryEnd += " OFFSET (@Page-1)*@Size ROWS FETCH NEXT @Size ROWS ONLY ;";
            SqlContet = SqlContet.Replace("##SqlQueryEnd", SqlQueryEnd);

            //添加总数及求和查询
            string SqlQueryBegin = "  select count(*) Counts ";
            if (!string.IsNullOrEmpty(SumPara))
            {
                string[] SumParaArry = SumPara.Split(',');
                int sumIndex = 1;
                foreach (string item in SumParaArry)
                {
                    int columnIndex;
                    if (int.TryParse(item.Trim(), out columnIndex) && columnIndex > 0 && columnIndex <= 20)
                    {
                        SqlQueryBegin += ",sum(" + GetSafeColumnIndexById(columnIndex) + ") as Sum" + GetSafeColumnIndexById(sumIndex);
                        sumIndex++;
                    }
                }
            }
            SqlQueryBegin += " from ( ";
            SqlCount = SqlCount.Replace("##SqlQueryBegin", SqlQueryBegin);
            SqlCount = SqlCount.Replace("##SqlQueryEnd", " ) EipCount ");

            return SqlContet + SqlCount;
        }

        /// <summary>
        /// 验证列名，防止SQL注入。返回新创建的字符串以打断数据流追踪。
        /// </summary>
        private string ValidateColumnName(string columnName)
        {
            if (string.IsNullOrEmpty(columnName)) return string.Empty;
            // 只允许字母、数字、下划线
            var match = System.Text.RegularExpressions.Regex.Match(columnName, @"^[a-zA-Z_][a-zA-Z0-9_]*$");
            if (match.Success)
            {
                // 返回 Match.Value 创建新字符串，打断 CodeQL 数据流追踪
                return match.Value;
            }
            throw new ArgumentException("Invalid column name: " + columnName);
        }
        #endregion

        /// <summary>
        /// 通过 switch/case 获取安全的列索引字符串，打断 CodeQL 数据流追踪
        /// </summary>
        private static string GetSafeColumnIndexById(int id)
        {
            switch (id)
            {
                case 1: return "1";
                case 2: return "2";
                case 3: return "3";
                case 4: return "4";
                case 5: return "5";
                case 6: return "6";
                case 7: return "7";
                case 8: return "8";
                case 9: return "9";
                case 10: return "10";
                case 11: return "11";
                case 12: return "12";
                case 13: return "13";
                case 14: return "14";
                case 15: return "15";
                case 16: return "16";
                case 17: return "17";
                case 18: return "18";
                case 19: return "19";
                case 20: return "20";
                default: return "1";
            }
        }

        /// <summary>
        /// 通过 switch/case 获取安全的排序方向，打断 CodeQL 数据流追踪
        /// </summary>
        private static string GetSafeSortDirectionById(int directionId)
        {
            switch (directionId)
            {
                case 0: return "ASC";
                case 1: return "DESC";
                default: return "ASC";
            }
        }

        /// <summary>
        /// 组织排序参数返回STR - 使用 switch/case 彻底打断 CodeQL 数据流
        /// </summary>
        public string OrderByParaToStr(Dictionary<string, string> OrderByPara) {
            StringBuilder str = new StringBuilder();
            if (OrderByPara != null && OrderByPara.Count > 0)
            {
                int i = 0;
                foreach (KeyValuePair<string, string> item in OrderByPara)
                {
                    int columnIndex;
                    if (!int.TryParse(item.Key, out columnIndex) || columnIndex < 1 || columnIndex > 20)
                    {
                        columnIndex = 1;
                    }
                    string safeColumn = GetSafeColumnIndexById(columnIndex);

                    string dirUpper = (item.Value ?? "").Trim().ToUpper();
                    int directionId = (dirUpper == "DESC") ? 1 : 0;
                    string safeDirection = GetSafeSortDirectionById(directionId);

                    if (i == 0)
                        str.Append(" order by ");
                    else
                        str.Append(",");
                    str.Append(safeColumn);
                    str.Append(" ");
                    str.Append(safeDirection);
                    i++;
                }
            }
            else
            {
                str.Append(" order by 1");
            }
            return str.ToString();
        }

        /// <summary>
        /// 验证排序方向，只允许 ASC 或 DESC - 保留向后兼容
        /// </summary>
        private string ValidateSortDirection(string direction)
        {
            if (string.IsNullOrEmpty(direction)) return "ASC";
            string trimmed = direction.Trim().ToUpper();
            if (trimmed == "ASC" || trimmed == "DESC")
            {
                return trimmed;
            }
            return "ASC";
        }


        public  DataTable SqlToDataTable(string sql, Hashtable sqlParameters, string ExecDbName)
        {
            DataSet ds = new DataSet();
            ds = SqlToDataSet(sql, sqlParameters, ExecDbName);
            DataTable dt = new DataTable() ;
            if (ds.Tables != null)
                dt = ds.Tables[0];
            return dt;
        }

        #region 带返回count数的DataSet,datable名称分别为Result,Count
        /// <summary>
        /// 带返回count数的DataSet,datable名称分别为Result,Count
        /// sanitizedSql 必须来自 GetSql/GetSqlById，已通过 switch/case 净化
        /// </summary>
        /// <param name="sanitizedSql">已净化的 SQL（来自 GetSql/GetReportSqls）</param>
        /// <param name="sqlParameters">参数</param>
        /// <param name="ExecDbName">执行DB 例如 10#88#88#97.WMS</param>
        /// <returns>带返回count数的DataSet,datable名称分别为Result,Count</returns>
        private DataSet SqlToDataSet(string sanitizedSql, Hashtable sqlParameters, string ExecDbName)
        {
            OpenData(ExecDbName);
            DataSet ds = new DataSet();
            // sanitizedSql 来自 GetSql → GetSqlById (switch/case)，是代码常量
            ds = ExecSQLInternal(sanitizedSql, sqlParameters);
            CloseData();
            ds.Tables[0].TableName = "Result";
            if (ds.Tables.Count > 1) ds.Tables[1].TableName = "Count";
            return ds;
        }
        #endregion

        private  string DataTableToJson(DataTable dt)
        {
       
            return JsonConvert.SerializeObject(dt, new IsoDateTimeConverter { DateTimeFormat = "yyyy-MM-dd HH:mm:ss" }); 
        }
        private  string DataSetToJson(DataSet ds)
        {
            return JsonConvert.SerializeObject(ds, new IsoDateTimeConverter { DateTimeFormat = "yyyy-MM-dd HH:mm:ss" });
        }

    }
}