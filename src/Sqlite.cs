using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.IO;

namespace Radar {
// Windows 10+ system SQLite. All values are bound; no user value is concatenated into SQL.
public sealed class Sqlite : IDisposable {
 IntPtr db;static readonly IntPtr Transient=new IntPtr(-1);
 [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_open_v2(byte[] f,out IntPtr d,int flags,IntPtr v);
 [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_close_v2(IntPtr d);
 [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_busy_timeout(IntPtr d,int ms);
 [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_prepare_v2(IntPtr d,byte[] sql,int n,out IntPtr s,IntPtr tail);
 [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_step(IntPtr s);
 [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_finalize(IntPtr s);
 [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_bind_null(IntPtr s,int i);
 [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_bind_int64(IntPtr s,int i,long v);
 [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_bind_double(IntPtr s,int i,double v);
 [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_bind_text(IntPtr s,int i,byte[] v,int n,IntPtr destructor);
 [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_column_count(IntPtr s);
 [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]static extern IntPtr sqlite3_column_name(IntPtr s,int i);
 [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_column_type(IntPtr s,int i);
 [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]static extern IntPtr sqlite3_column_text(IntPtr s,int i);
 [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]static extern long sqlite3_column_int64(IntPtr s,int i);
 [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]static extern double sqlite3_column_double(IntPtr s,int i);
 [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]static extern long sqlite3_last_insert_rowid(IntPtr d);
 [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]static extern IntPtr sqlite3_errmsg(IntPtr d);
 static byte[] Utf(string t){return Encoding.UTF8.GetBytes(t+"\0");}
 static string Str(IntPtr p){if(p==IntPtr.Zero)return null;int n=0;while(Marshal.ReadByte(p,n)!=0)n++;byte[] bytes=new byte[n];Marshal.Copy(p,bytes,0,n);return Encoding.UTF8.GetString(bytes);}
 public Sqlite(string file){Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file)));int rc=sqlite3_open_v2(Utf(file),out db,2|4|0x10000,IntPtr.Zero);if(rc!=0){Dispose();throw new IOException("数据库打开失败，请保留数据并从备份恢复。");}try{sqlite3_busy_timeout(db,5000);Exec("PRAGMA foreign_keys=ON");Exec("PRAGMA journal_mode=WAL");Exec("PRAGMA synchronous=FULL");}catch{Dispose();throw;}}
 public long LastId {get{return sqlite3_last_insert_rowid(db);}}
 IntPtr Prepare(string sql,object[] args){IntPtr stmt;int rc=sqlite3_prepare_v2(db,Utf(sql),-1,out stmt,IntPtr.Zero);if(rc!=0)throw new IOException("数据库语句失败: "+Str(sqlite3_errmsg(db)));try{for(int j=0;j<args.Length;j++){var x=args[j];int i=j+1;if(x==null)rc=sqlite3_bind_null(stmt,i);else if(x is double||x is float||x is decimal)rc=sqlite3_bind_double(stmt,i,Convert.ToDouble(x));else if(x is long||x is int||x is bool)rc=sqlite3_bind_int64(stmt,i,Convert.ToInt64(x));else{var b=Encoding.UTF8.GetBytes(Convert.ToString(x));rc=sqlite3_bind_text(stmt,i,b,b.Length,Transient);}if(rc!=0)throw new IOException("数据库参数绑定失败");}return stmt;}catch{sqlite3_finalize(stmt);throw;}}
 public int Exec(string sql,params object[] args){var s=Prepare(sql,args);try{int rc;do{rc=sqlite3_step(s);}while(rc==100);if(rc!=101)throw new IOException("数据库写入失败: "+Str(sqlite3_errmsg(db)));return rc;}finally{sqlite3_finalize(s);}}
 public List<Dictionary<string,object>> Query(string sql,params object[] args){var result=new List<Dictionary<string,object>>();var s=Prepare(sql,args);try{int rc;while((rc=sqlite3_step(s))==100){var row=new Dictionary<string,object>();for(int i=0;i<sqlite3_column_count(s);i++){int type=sqlite3_column_type(s,i);row[Str(sqlite3_column_name(s,i))]=type==5?null:type==1?(object)sqlite3_column_int64(s,i):type==2?(object)sqlite3_column_double(s,i):(object)Str(sqlite3_column_text(s,i));}result.Add(row);}if(rc!=101)throw new IOException("数据库读取失败: "+Str(sqlite3_errmsg(db)));return result;}finally{sqlite3_finalize(s);}}
 public object Scalar(string sql,params object[] args){var rows=Query(sql,args);if(rows.Count==0)return null;foreach(var v in rows[0].Values)return v;return null;}
 public void Transaction(Action action){Exec("BEGIN IMMEDIATE");try{action();Exec("COMMIT");}catch{Exec("ROLLBACK");throw;}}
 public void Dispose(){if(db!=IntPtr.Zero){sqlite3_close_v2(db);db=IntPtr.Zero;}}
}
}
