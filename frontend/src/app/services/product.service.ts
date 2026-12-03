import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable, timeout } from 'rxjs';
import { Product, CreateProduct, UpdateProduct, DashboardStats, HomeSummary, Movement, MovementResult, MonthlyReport, NewMovement, ReportSummary, StockAlert, Sale, NewSale, TodaySales, ProductSuggestion, Taxonomy } from '../models/product.model';

@Injectable({
  providedIn: 'root'
})
export class ProductService {
  // URL relativa: em dev passa pelo proxy; em produção o front é servido pelo mesmo host da API
  private readonly apiUrl = '/api/products';

  constructor(private http: HttpClient) { }

  getProducts(search?: string, category?: string): Observable<Product[]> {
    let params = new HttpParams();
    if (search) params = params.set('search', search);
    if (category) params = params.set('category', category);
    return this.http.get<Product[]>(this.apiUrl, { params });
  }

  getProduct(id: number): Observable<Product> {
    return this.http.get<Product>(`${this.apiUrl}/${id}`);
  }

  createProduct(product: CreateProduct): Observable<Product> {
    return this.http.post<Product>(this.apiUrl, product);
  }

  updateProduct(id: number, product: UpdateProduct): Observable<Product> {
    return this.http.put<Product>(`${this.apiUrl}/${id}`, product);
  }

  /** Variações zeradas ou no mínimo (zeradas primeiro). */
  getAlerts(): Observable<StockAlert[]> {
    return this.http.get<StockAlert[]>(`${this.apiUrl}/alerts`);
  }

  deleteProduct(id: number): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/${id}`);
  }

  getStats(): Observable<DashboardStats> {
    return this.http.get<DashboardStats>(`${this.apiUrl}/stats`);
  }

  /** Envia a foto (JPEG já reduzido) e recebe uma SUGESTÃO de cadastro; nada é gravado no servidor. */
  analyzeImage(image: Blob): Observable<ProductSuggestion> {
    const form = new FormData();
    form.append('image', image, 'foto.jpg');
    return this.http.post<ProductSuggestion>(`${this.apiUrl}/analyze-image`, form).pipe(timeout(45000));
  }

  getTaxonomy(): Observable<Taxonomy> {
    return this.http.get<Taxonomy>(`${this.apiUrl}/taxonomy`);
  }

  getCategories(): Observable<string[]> {
    return this.http.get<string[]>(`${this.apiUrl}/categories`);
  }

  // ---------- movimentações ----------
  addMovement(productId: number, movement: NewMovement): Observable<MovementResult> {
    return this.http.post<MovementResult>(`${this.apiUrl}/${productId}/movements`, movement).pipe(timeout(15000));
  }

  getProductMovements(productId: number, limit = 100): Observable<Movement[]> {
    return this.http.get<Movement[]>(`${this.apiUrl}/${productId}/movements`, { params: { limit } });
  }

  getMovements(filter: { type?: string; limit?: number } = {}): Observable<Movement[]> {
    let params = new HttpParams().set('limit', filter.limit ?? 50);
    if (filter.type) params = params.set('type', filter.type);
    return this.http.get<Movement[]>('/api/movements', { params });
  }

  // ---------- imagem ----------
  uploadImage(productId: number, file: File): Observable<Product> {
    const form = new FormData();
    form.append('file', file);
    return this.http.put<Product>(`${this.apiUrl}/${productId}/image`, form);
  }

  deleteImage(productId: number): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/${productId}/image`);
  }

  // ---------- vendas ----------
  /** Venda inteira numa requisição: ou tudo sai do estoque, ou nada. */
  createSale(sale: NewSale): Observable<Sale> {
    return this.http.post<Sale>('/api/sales', sale).pipe(timeout(20000));
  }

  undoSale(id: number): Observable<Sale> {
    return this.http.post<Sale>(`/api/sales/${id}/undo`, {}).pipe(timeout(20000));
  }

  /** Mais recentes primeiro (o funcionário recebe só as próprias). */
  getSales(limit = 20): Observable<Sale[]> {
    return this.http.get<Sale[]>('/api/sales', { params: { limit } });
  }

  /** Totais do dia calculados no servidor (o vendedor recebe só os próprios). */
  getTodaySales(): Observable<TodaySales> {
    return this.http.get<TodaySales>('/api/sales/today');
  }

  // ---------- relatórios ----------
  /** Resumo do Início numa chamada: semana, mais vendidos, parados e (Dono) pagamentos de hoje. */
  getHome(): Observable<HomeSummary> {
    return this.http.get<HomeSummary>('/api/reports/home');
  }

  getReport(days = 30): Observable<ReportSummary> {
    return this.http.get<ReportSummary>('/api/reports/summary', { params: { days } });
  }

  /** Vendas por mês nos últimos 24 meses e o ano até hoje comparado ao mesmo período do ano anterior. */
  getMonthly(): Observable<MonthlyReport> {
    return this.http.get<MonthlyReport>('/api/reports/monthly');
  }
}
