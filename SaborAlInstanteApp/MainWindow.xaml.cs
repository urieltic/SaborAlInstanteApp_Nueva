using System;
using System.Data;
using System.Windows;
using Npgsql; // Cambiado a Npgsql

namespace SaborAlInstanteApp
{
    public partial class MainWindow : Window
    {
        private int numeroMesaCliente;

        public MainWindow(int mesa)
        {
            InitializeComponent();
            this.numeroMesaCliente = mesa;
            this.Title = $"Sabor Al Instante - Mesa {numeroMesaCliente}";
            CargarMenuEnPantalla();
        }

        public MainWindow()
        {
            InitializeComponent();
            this.numeroMesaCliente = 1;
            CargarMenuEnPantalla();
        }

        private void CargarMenuEnPantalla()
        {
            try
            {
                using (NpgsqlConnection con = ConexionBD.ObtenerConexion())
                {
                    string query = "SELECT Id, Nombre, Precio, TiempoPreparacion, ImagenURL FROM Menu";
                    using (NpgsqlCommand cmd = new NpgsqlCommand(query, con))
                    using (NpgsqlDataAdapter adapter = new NpgsqlDataAdapter(cmd))
                    {
                        DataTable dt = new DataTable();
                        adapter.Fill(dt);
                        dgMenuCliente.ItemsSource = dt.DefaultView;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al cargar menú: " + ex.Message);
            }
        }

        private void btnEnviarPedido_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                using (NpgsqlConnection con = ConexionBD.ObtenerConexion())
                {
                    string query = "INSERT INTO Pedidos (Mesa, ContenidoPedido, FechaPedido) VALUES (@mesa, @contenido, @fecha)";
                    using (NpgsqlCommand cmd = new NpgsqlCommand(query, con))
                    {
                        cmd.Parameters.AddWithValue("mesa", numeroMesaCliente);
                        cmd.Parameters.AddWithValue("contenido", "Pedido de prueba simulado");
                        cmd.Parameters.AddWithValue("fecha", DateTime.Now);

                        con.Open();
                        cmd.ExecuteNonQuery();
                    }
                }
                MessageBox.Show($"¡Pedido enviado con éxito desde la Mesa {numeroMesaCliente}!", "Éxito", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al enviar pedido: " + ex.Message);
            }
        }
    }
}