package com.example.bakerymobile

import android.os.Bundle
import android.view.View
import android.widget.Button
import android.widget.EditText
import android.widget.LinearLayout
import android.widget.TextView
import android.widget.Toast
import androidx.appcompat.app.AppCompatActivity
import retrofit2.Call
import retrofit2.Callback
import retrofit2.Response

class MainActivity : AppCompatActivity() {

    private lateinit var authCard: LinearLayout
    private lateinit var mainPanel: LinearLayout
    private lateinit var tvUserBadge: TextView
    private lateinit var tvOrdersList: TextView
    private lateinit var tvPlanResult: TextView
    private lateinit var etShiftDate: EditText
    private var currentUserId = 1

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_main)

        authCard = findViewById(R.id.authCard)
        mainPanel = findViewById(R.id.mainPanel)
        tvUserBadge = findViewById(R.id.tvUserBadge)
        tvOrdersList = findViewById(R.id.tvOrdersList)
        tvPlanResult = findViewById(R.id.tvPlanResult)
        etShiftDate = findViewById(R.id.etShiftDate)

        val etLogin = findViewById<EditText>(R.id.etLogin)
        val etPassword = findViewById<EditText>(R.id.etPassword)

        findViewById<Button>(R.id.btnLogin).setOnClickListener {
            val login = etLogin.text.toString().trim()
            val pass = etPassword.text.toString().trim()
            doLogin(login, pass)
        }

        findViewById<Button>(R.id.btnRefresh).setOnClickListener { loadOrders() }
        findViewById<Button>(R.id.btnCreateOrder).setOnClickListener { addSampleOrder() }
        findViewById<Button>(R.id.btnShipFirst).setOnClickListener { shipFirstNewOrder() }
        findViewById<Button>(R.id.btnCalcShift).setOnClickListener { calculateShift() }
    }

    private fun doLogin(login: String, pass: String) {
        RetrofitClient.instance.login(LoginRequest(login, pass)).enqueue(object : Callback<LoginResponse> {
            override fun onResponse(call: Call<LoginResponse>, response: Response<LoginResponse>) {
                val user = response.body()
                if (response.isSuccessful && user != null) {
                    currentUserId = user.id
                    tvUserBadge.text = "Оператор: ${user.login} (${user.role.uppercase()})"
                    authCard.visibility = View.GONE
                    mainPanel.visibility = View.VISIBLE
                    loadOrders()
                } else {
                    Toast.makeText(this@MainActivity, "Ошибка входа: неверный логин или пароль", Toast.LENGTH_SHORT).show()
                }
            }

            override fun onFailure(call: Call<LoginResponse>, t: Throwable) {
                Toast.makeText(this@MainActivity, "Сервер недоступен: ${t.message}", Toast.LENGTH_LONG).show()
            }
        })
    }

    private fun loadOrders() {
        RetrofitClient.instance.getOrders().enqueue(object : Callback<List<OrderDto>> {
            override fun onResponse(call: Call<List<OrderDto>>, response: Response<List<OrderDto>>) {
                val orders = response.body() ?: return
                if (orders.isEmpty()) {
                    tvOrdersList.text = "Активных заявок пока нет"
                    return
                }
                val sb = StringBuilder()
                for (o in orders.takeLast(6)) {
                    val itemsText = o.items.joinToString(", ") { "${it.product?.code ?: "PRD"}: ${it.qtyOrdered} шт." }
                    sb.append("#${o.id} | ${o.shopCode} [${o.status.uppercase()}]\n")
                    sb.append("Дата: ${o.targetDate.take(10)}\n")
                    sb.append("Состав: $itemsText\n\n")
                }
                tvOrdersList.text = sb.toString().trim()
            }

            override fun onFailure(call: Call<List<OrderDto>>, t: Throwable) {
                tvOrdersList.text = "Ошибка загрузки: ${t.message}"
            }
        })
    }

    private fun addSampleOrder() {
        val dateStr = etShiftDate.text.toString().trim()
        val req = CreateOrderRequest(
            shopCode = "SHOP-06",
            targetDate = dateStr,
            createdBy = currentUserId,
            items = listOf(CreateOrderItem(1, 50), CreateOrderItem(2, 30))
        )
        RetrofitClient.instance.createOrder(req).enqueue(object : Callback<OrderDto> {
            override fun onResponse(call: Call<OrderDto>, response: Response<OrderDto>) {
                if (response.isSuccessful) {
                    Toast.makeText(this@MainActivity, "Заявка SHOP-06 добавлена", Toast.LENGTH_SHORT).show()
                    loadOrders()
                }
            }

            override fun onFailure(call: Call<OrderDto>, t: Throwable) {
                Toast.makeText(this@MainActivity, "Ошибка: ${t.message}", Toast.LENGTH_SHORT).show()
            }
        })
    }

    private fun shipFirstNewOrder() {
        RetrofitClient.instance.getOrders().enqueue(object : Callback<List<OrderDto>> {
            override fun onResponse(call: Call<List<OrderDto>>, response: Response<List<OrderDto>>) {
                val target = response.body()?.firstOrNull { it.status == "new" }
                if (target == null) {
                    Toast.makeText(this@MainActivity, "Нет заявок со статусом NEW", Toast.LENGTH_SHORT).show()
                    return
                }
                val updates = target.items.map { ShipmentUpdate(it.id, it.qtyOrdered) }
                RetrofitClient.instance.shipOrder(target.id, updates).enqueue(object : Callback<OrderDto> {
                    override fun onResponse(call: Call<OrderDto>, resp: Response<OrderDto>) {
                        if (resp.isSuccessful) {
                            Toast.makeText(this@MainActivity, "Лотки по #${target.id} (${target.shopCode}) отгружены", Toast.LENGTH_SHORT).show()
                            loadOrders()
                        }
                    }

                    override fun onFailure(call: Call<OrderDto>, t: Throwable) {}
                })
            }

            override fun onFailure(call: Call<List<OrderDto>>, t: Throwable) {}
        })
    }

    private fun calculateShift() {
        val dateStr = etShiftDate.text.toString().trim()
        RetrofitClient.instance.calculateProduction(dateStr, 1.05).enqueue(object : Callback<ProductionPlanResult> {
            override fun onResponse(call: Call<ProductionPlanResult>, response: Response<ProductionPlanResult>) {
                val res = response.body()
                if (response.isSuccessful && res != null) {
                    val sb = StringBuilder()
                    sb.append("Дата: ${res.date} | Seed: ${res.seedUsed}\n")
                    sb.append(if (res.canStartShift) "СТАТУС: СЫРЬЯ ДОСТАТОЧНО\n\n" else "СТАТУС: ДЕФИЦИТ / НЕТ ЗАЯВОК\n\n")
                    sb.append("ЗАДАНИЕ ЦЕХУ:\n")
                    if (res.tasks.isEmpty()) {
                        sb.append("Нет новых заявок на эту дату\n")
                    } else {
                        for (t in res.tasks) {
                            sb.append("- ${t.productCode}: заказ ${t.orderedQty} -> план ${t.plannedQty} шт. (${t.traysRequired} лотков)\n")
                        }
                    }
                    sb.append("\nРАСХОД СЫРЬЯ:\n")
                    for (m in res.materials) {
                        sb.append("- ${m.materialCode}: нужно ${m.requiredQty} ${m.unit} (остаток: ${m.inStockQty})\n")
                    }
                    tvPlanResult.text = sb.toString().trim()
                }
            }

            override fun onFailure(call: Call<ProductionPlanResult>, t: Throwable) {
                tvPlanResult.text = "Ошибка расчёта: ${t.message}"
            }
        })
    }
}
