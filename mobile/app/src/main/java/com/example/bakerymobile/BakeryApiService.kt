package com.example.bakerymobile

import retrofit2.Call
import retrofit2.Retrofit
import retrofit2.converter.gson.GsonConverterFactory
import retrofit2.http.Body
import retrofit2.http.GET
import retrofit2.http.PATCH
import retrofit2.http.POST
import retrofit2.http.Path
import retrofit2.http.Query

data class LoginRequest(val login: String, val password: String)
data class LoginResponse(val id: Int, val login: String, val role: String, val token: String)
data class ProductDto(val id: Int, val code: String, val category: String, val trayCapacity: Int)
data class OrderItemDto(val id: Int, val productId: Int, val qtyOrdered: Int, val qtyShipped: Int, val qtyReturned: Int, val product: ProductDto?)
data class OrderDto(val id: Int, val shopCode: String, val targetDate: String, val status: String, val items: List<OrderItemDto>)
data class CreateOrderItem(val productId: Int, val qtyOrdered: Int)
data class CreateOrderRequest(val shopCode: String, val targetDate: String, val createdBy: Int, val items: List<CreateOrderItem>)
data class ShipmentUpdate(val orderItemId: Int, val qtyShipped: Int)
data class ReturnUpdate(val orderItemId: Int, val qtyReturned: Int)
data class ProductionTaskDto(val productCode: String, val orderedQty: Int, val plannedQty: Int, val traysRequired: Int)
data class MaterialNeedDto(val materialCode: String, val unit: String, val requiredQty: Double, val inStockQty: Double, val deficitQty: Double)
data class ProductionPlanResult(val date: String, val seedUsed: Int, val canStartShift: Boolean, val tasks: List<ProductionTaskDto>, val materials: List<MaterialNeedDto>)

interface BakeryApiService {
    @POST("auth/login")
    fun login(@Body req: LoginRequest): Call<LoginResponse>

    @GET("orders")
    fun getOrders(@Query("date") date: String? = null): Call<List<OrderDto>>

    @POST("orders")
    fun createOrder(@Body req: CreateOrderRequest): Call<OrderDto>

    @PATCH("orders/{id}/shipment")
    fun shipOrder(@Path("id") id: Int, @Body updates: List<ShipmentUpdate>): Call<OrderDto>

    @PATCH("orders/{id}/return")
    fun returnOrder(@Path("id") id: Int, @Body updates: List<ReturnUpdate>): Call<OrderDto>

    @POST("production/calculate")
    fun calculateProduction(@Query("date") date: String, @Query("reserve") reserve: Double = 1.05): Call<ProductionPlanResult>
}

object RetrofitClient {
    private const val BASE_URL = "http://localhost:5118/api/"

    val instance: BakeryApiService by lazy {
        Retrofit.Builder()
            .baseUrl(BASE_URL)
            .addConverterFactory(GsonConverterFactory.create())
            .build()
            .create(BakeryApiService::class.java)
    }
}
