import { HttpClient, HttpParams, HttpResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import {
  Cliente,
  ClienteResumo,
  Servico,
  ServicoResumo,
  Competencia,
  CompetenciaResumo,
  DadosServico,
  DadosTomador,
  Emissor,
  Linha,
  LinhaResumo,
  Municipio,
  Lote,
  NotaDetalhe,
  PreviaEmissao,
  Recorrencia,
  RecorrenciaResumo,
  ResultadoLote,
  CenarioSimulacao,
  PreviaDps,
  ReferenciaServico,
  ResumoDados,
  Sistema,
} from './modelos';

export interface SalvarRecorrencia {
  identificacao: string | null;
  clienteId: number;
  servicoCatalogoId: number;
  descricaoPersonalizada: string | null;
  informacoesComplementaresPersonalizadas: string | null;
  camposVariaveis: string;
  referenciaServico: ReferenciaServico;
  observacoes: string | null;
  versao: number | null;
}

export interface AtualizarNota {
  versao: number;
  valor: number | null;
  /** AAAA-MM-01 */
  mesReferencia?: string | null;
  descricao?: string | null;
  informacoesComplementares?: string | null;
  cenarioSimulacao?: CenarioSimulacao | null;
  identificacao?: string | null;
  tomador?: DadosTomador | null;
  servico?: DadosServico | null;
}

export interface CriarAvulsa {
  identificacao: string | null;
  clienteId: number;
  servicoCatalogoId: number;
  descricao: string | null;
  informacoesComplementares: string | null;
  valor: number | null;
  cenarioSimulacao: CenarioSimulacao | null;
  mesReferencia: string | null;
}

export interface SalvarCliente {
  dados: DadosTomador;
  issRetido: boolean;
  observacoes: string | null;
  versao: number | null;
}

export interface SalvarServico {
  nome: string;
  dados: DadosServico;
  versao: number | null;
}

/** Cliente tipado da API. Todas as rotas exigem sessão autenticada, exceto /auth. */
@Injectable({ providedIn: 'root' })
export class Api {
  private readonly http = inject(HttpClient);

  sistema(): Observable<Sistema> {
    return this.http.get<Sistema>('/api/sistema');
  }

  /** Nome e UF do município pelo código IBGE (tabela embutida no servidor). */
  municipio(codigo: string): Observable<Municipio> {
    return this.http.get<Municipio>(`/api/municipios/${encodeURIComponent(codigo)}`);
  }

  // Emissor
  emissor(): Observable<Emissor> {
    return this.http.get<Emissor>('/api/emissor');
  }
  salvarEmissor(dto: Omit<Emissor, 'configurado' | 'pendenciasConfirmacao' | 'atualizadoEm'>): Observable<Emissor> {
    return this.http.put<Emissor>('/api/emissor', dto);
  }

  // Limpeza dos dados de teste (mantém o emissor)
  resumoDados(): Observable<ResumoDados> {
    return this.http.get<ResumoDados>('/api/manutencao/dados');
  }
  apagarDados(confirmacao: string): Observable<ResumoDados> {
    return this.http.post<ResumoDados>('/api/manutencao/apagar-dados', { confirmacao });
  }

  // Clientes
  clientes(incluirInativos = false): Observable<ClienteResumo[]> {
    return this.http.get<ClienteResumo[]>('/api/clientes', { params: new HttpParams().set('incluirInativos', incluirInativos) });
  }
  cliente(id: number): Observable<Cliente> {
    return this.http.get<Cliente>(`/api/clientes/${id}`);
  }
  salvarCliente(id: number | null, dto: SalvarCliente): Observable<Cliente> {
    return id ? this.http.put<Cliente>(`/api/clientes/${id}`, dto) : this.http.post<Cliente>('/api/clientes', dto);
  }
  definirClienteAtivo(id: number, ativo: boolean): Observable<void> {
    return this.http.post<void>(`/api/clientes/${id}/${ativo ? 'reativar' : 'desativar'}`, {});
  }

  // Serviços
  servicos(incluirInativos = false): Observable<ServicoResumo[]> {
    return this.http.get<ServicoResumo[]>('/api/servicos', { params: new HttpParams().set('incluirInativos', incluirInativos) });
  }
  servico(id: number): Observable<Servico> {
    return this.http.get<Servico>(`/api/servicos/${id}`);
  }
  salvarServico(id: number | null, dto: SalvarServico): Observable<Servico> {
    return id ? this.http.put<Servico>(`/api/servicos/${id}`, dto) : this.http.post<Servico>('/api/servicos', dto);
  }
  definirServicoAtivo(id: number, ativo: boolean): Observable<void> {
    return this.http.post<void>(`/api/servicos/${id}/${ativo ? 'reativar' : 'desativar'}`, {});
  }

  // Recorrências
  recorrencias(incluirInativas = true): Observable<RecorrenciaResumo[]> {
    return this.http.get<RecorrenciaResumo[]>('/api/recorrencias', {
      params: new HttpParams().set('incluirInativas', incluirInativas),
    });
  }
  recorrencia(id: number): Observable<Recorrencia> {
    return this.http.get<Recorrencia>(`/api/recorrencias/${id}`);
  }
  criarRecorrencia(dto: SalvarRecorrencia): Observable<Recorrencia> {
    return this.http.post<Recorrencia>('/api/recorrencias', dto);
  }
  atualizarRecorrencia(id: number, dto: SalvarRecorrencia): Observable<Recorrencia> {
    return this.http.put<Recorrencia>(`/api/recorrencias/${id}`, dto);
  }
  definirAtiva(id: number, ativa: boolean): Observable<void> {
    return this.http.post<void>(`/api/recorrencias/${id}/${ativa ? 'reativar' : 'desativar'}`, {});
  }

  // Competências
  competencias(): Observable<CompetenciaResumo[]> {
    return this.http.get<CompetenciaResumo[]>('/api/competencias');
  }
  competencia(ano: number, mes: number): Observable<Competencia> {
    return this.http.get<Competencia>(`/api/competencias/${ano}/${mes}`);
  }
  abrirCompetencia(ano: number, mes: number): Observable<Competencia> {
    return this.http.post<Competencia>(`/api/competencias/${ano}/${mes}/abrir`, {});
  }
  previaEmissao(competenciaId: number): Observable<PreviaEmissao> {
    return this.http.get<PreviaEmissao>(`/api/competencias/${competenciaId}/emissao/previa`);
  }
  solicitarEmissao(competenciaId: number, chaveIdempotencia: string, notaIds: number[], valorTotal: number): Observable<Lote> {
    return this.http.post<Lote>(`/api/competencias/${competenciaId}/emissao`, { chaveIdempotencia, notaIds, valorTotal });
  }
  criarAvulsa(competenciaId: number, dto: CriarAvulsa): Observable<NotaDetalhe> {
    return this.http.post<NotaDetalhe>(`/api/competencias/${competenciaId}/avulsas`, dto);
  }

  // Notas
  nota(id: number): Observable<NotaDetalhe> {
    return this.http.get<NotaDetalhe>(`/api/notas/${id}`);
  }
  atualizarNota(id: number, dto: AtualizarNota): Observable<NotaDetalhe> {
    return this.http.put<NotaDetalhe>(`/api/notas/${id}`, dto);
  }
  atualizarValor(linha: Pick<Linha, 'id' | 'versao'>, valor: number | null): Observable<LinhaResumo> {
    return this.http.put<LinhaResumo>(`/api/notas/${linha.id}/valor`, { versao: linha.versao, valor });
  }
  copiarValorAnterior(ids: number[], sobrescrever: boolean): Observable<ResultadoLote> {
    return this.http.post<ResultadoLote>('/api/notas/copiar-valor-anterior', { ids, sobrescrever });
  }
  marcarProntas(ids: number[]): Observable<ResultadoLote> {
    return this.http.post<ResultadoLote>('/api/notas/marcar-prontas', { ids });
  }
  voltarPendente(ids: number[]): Observable<ResultadoLote> {
    return this.http.post<ResultadoLote>('/api/notas/voltar-pendente', { ids });
  }
  ignorar(ids: number[], motivo: string | null): Observable<ResultadoLote> {
    return this.http.post<ResultadoLote>('/api/notas/ignorar', { ids, motivo });
  }
  restaurar(ids: number[]): Observable<ResultadoLote> {
    return this.http.post<ResultadoLote>('/api/notas/restaurar', { ids });
  }
  atualizarDoCadastro(id: number): Observable<NotaDetalhe> {
    return this.http.post<NotaDetalhe>(`/api/notas/${id}/atualizar-cadastro`, {});
  }
  consultar(id: number): Observable<void> {
    return this.http.post<void>(`/api/notas/${id}/consultar`, {});
  }
  excluirAvulsa(id: number): Observable<void> {
    return this.http.delete<void>(`/api/notas/${id}`);
  }
  dadosEnviados(notaId: number, tentativaId: number): Observable<string> {
    return this.http.get(`/api/notas/${notaId}/tentativas/${tentativaId}/dados`, { responseType: 'text' });
  }
  previaDpsNacional(id: number): Observable<PreviaDps> {
    return this.http.get<PreviaDps>(`/api/notas/${id}/dps-nacional`);
  }
  /** Download autenticado (cookie de sessão), sem expor o documento por URL pública. */
  baixar(url: string): Observable<HttpResponse<Blob>> {
    return this.http.get(url, { responseType: 'blob', observe: 'response' });
  }
}
