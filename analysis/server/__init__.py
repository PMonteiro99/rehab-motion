"""Carrega analysis/.env (credenciais do Supabase e chave da API) antes de importar o resto."""
import os

try:
    from dotenv import load_dotenv
    load_dotenv(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".env"))
except ImportError:  # sem python-dotenv: usa só as variáveis de ambiente
    pass
