export interface Product {
  id: number;
  name: string;
  description?: string;
  category: string;
  quantity: number;
  price: number;
  minStock: number;
  createdAt: string;
  updatedAt: string;
}

export interface CreateProduct {
  name: string;
  description?: string;
  category: string;
  quantity: number;
  price: number;
  minStock: number;
}

export interface UpdateProduct {
  name: string;
  description?: string;
  category: string;
  quantity: number;
  price: number;
  minStock: number;
}

export interface DashboardStats {
  totalProducts: number;
  totalItems: number;
  totalValue: number;
  lowStockCount: number;
  outOfStockCount: number;
  categories: number;
}

/** Sugestão devolvida pela análise da foto (apenas sugestão; o usuário revisa antes de salvar). */
export interface ProductSuggestion {
  name: string;
  description?: string | null;
  category: string;
}
