using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.IO;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Text.Json;
using System.Windows.Forms;


namespace データベース更新ツール
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();
        }

        /// <summary>
        /// ファイル選択ボタン押下
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void button1_Click(object sender, EventArgs e)
        {
            textBox2.Clear();

            using (OpenFileDialog openFileDialog = new OpenFileDialog())
            {
                openFileDialog.Title = "ファイルを選択してください";
                openFileDialog.Filter = "すべてのファイル (*.*)|*.*";
                openFileDialog.Multiselect = false; // 複数選択を許可する場合は true に

                if (openFileDialog.ShowDialog() == DialogResult.OK)
                {
                    string selectedFile = openFileDialog.FileName;

                    if (IsSQLiteFile(selectedFile))
                    {
                        textBox1.Text = selectedFile;
                        ShowMigrations(selectedFile);
                    }
                }
            }
        }

        /// <summary>
        /// SQLiteファイルのチェック
        /// </summary>
        /// <param name="filePath"></param>
        /// <returns></returns>
        public static bool IsSQLiteFile(string filePath)
        {
            if (!File.Exists(filePath))
            {
                MessageBox.Show("ファイルがありません。", "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }

            try
            {
                using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read))
                {
                    byte[] header = new byte[16];
                    int bytesRead = fs.Read(header, 0, 16);

                    // ヘッダーが足りない場合
                    if (bytesRead < 16)
                    {
                        MessageBox.Show("これはSQLiteデータベースではありません。", "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return false;
                    }

                    string headerString = System.Text.Encoding.ASCII.GetString(header);
                    if(headerString == "SQLite format 3\0")
                    {
                        return true;
                    }
                    else
                    {
                        MessageBox.Show("これはSQLiteデータベースではありません。", "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return false;
                    }
                }
            }
            catch (IOException ex)
            {
                MessageBox.Show("ファイルが別のプロセスで使用されています。詳細：" + ex.Message, "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
            catch
            {
                MessageBox.Show("予期せぬエラーが発生しました。", "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        /// <summary>
        /// マイグレーション表示
        /// </summary>
        /// <param name="dbPath"></param>
        private void ShowMigrations(string dbPath)
        {
            string connStr = $"Data Source={dbPath};";
            using (var conn = new SQLiteConnection(connStr))
            {
                conn.Open();

                textBox2.AppendText("SQLiteデータベースです。" + Environment.NewLine);

                SQLiteCommand command = conn.CreateCommand();
                command.CommandText = "SELECT MigrationId FROM __EFMigrationsHistory";
                try
                {
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            string migrationId = reader.GetString(0);
                            textBox2.AppendText(migrationId + Environment.NewLine);
                        }
                    }
                }
                catch (Exception ex)
                {
                    textBox2.AppendText(ex.Message + Environment.NewLine);
                }
                finally
                {
                    conn.Close();
                }
            }
        }

        private void textBox1_Validated(object sender, EventArgs e)
        {
            textBox2.Clear();

            if (string.IsNullOrWhiteSpace(textBox1.Text))
            {
                return;
            }

            if (IsSQLiteFile(textBox1.Text))
            {
                ShowMigrations(textBox1.Text);  
            }
        }

        private void button2_Click(object sender, EventArgs e)
        {
            textBox3.Clear();

            if (!IsSQLiteFile(textBox1.Text))
            {
                return;
            }

            string exePath = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            string jsonFilePath = Path.Combine(exePath, "query.json");
            if (!File.Exists(jsonFilePath))
            {
                textBox3.AppendText("query.jsonがありません。" + Environment.NewLine);
                MessageBox.Show("データベースの更新に失敗しました。", "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            // JSON読み込み＆デシリアライズ
            string json = File.ReadAllText(jsonFilePath);
            var queryFile = JsonSerializer.Deserialize<QueryClass>(json);

            string connStr = $"Data Source={textBox1.Text};";
            using (var conn = new SQLiteConnection(connStr))
            {
                conn.Open();
                using (var transaction = conn.BeginTransaction())
                {
                    try
                    {
                        foreach (var cmdText in queryFile.Query)
                        {
                            using (var cmd = conn.CreateCommand())
                            {
                                cmd.CommandText = cmdText;
                                cmd.ExecuteNonQuery();

                                textBox3.AppendText(cmdText + Environment.NewLine);
                            }
                        }
                        transaction.Commit();
                    }
                    catch (Exception ex)
                    {
                        transaction.Rollback();
                        textBox3.AppendText("データベースの更新を取り消しました。"+ ex.Message + Environment.NewLine);
                        MessageBox.Show("データベースの更新に失敗しました。", "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                    finally
                    {
                        conn.Close();
                    }
                }
            }

            textBox3.AppendText("データベースを更新しました。" + Environment.NewLine);
            MessageBox.Show("データベースの更新に成功しました。", "成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    public class QueryClass
    {
        public List<string> Query { get; set; } = new List<string>();
    }
}
